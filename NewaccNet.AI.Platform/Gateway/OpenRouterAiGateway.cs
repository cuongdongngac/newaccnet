using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform.Configuration;

namespace NewaccNet.AI.Platform.Gateway
{
    internal sealed class OpenRouterAiGateway : IAiGateway, IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly bool _ownsHttpClient;
        private readonly AiPlatformOptions _options;

        public OpenRouterAiGateway(AiPlatformOptions options, HttpClient? httpClient = null)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _ownsHttpClient = httpClient == null;
            _httpClient = httpClient ?? new HttpClient();

            if (_httpClient.BaseAddress == null)
            {
                var baseUri = string.IsNullOrWhiteSpace(_options.BaseUrl)
                    ? AiPlatformOptions.DefaultBaseUrl
                    : _options.BaseUrl;
                if (!baseUri.EndsWith("/")) baseUri += "/";
                _httpClient.BaseAddress = new Uri(baseUri);
            }
        }

        public void Dispose()
        {
            if (_ownsHttpClient)
            {
                _httpClient.Dispose();
            }
        }

        public async Task<GatewayResponse> SendAsync(GatewayRequest request, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                throw new InvalidOperationException("Chưa cấu hình OpenRouter API Key.");
            }

            var requestBody = BuildRequestBody(request);
            var jsonContent = JsonSerializer.Serialize(requestBody);

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
            {
                Content = new StringContent(jsonContent, Encoding.UTF8, "application/json")
            };

            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
            if (!string.IsNullOrWhiteSpace(_options.HttpReferer))
            {
                httpRequest.Headers.Add("HTTP-Referer", _options.HttpReferer);
            }
            if (!string.IsNullOrWhiteSpace(_options.AppTitle))
            {
                httpRequest.Headers.Add("X-Title", _options.AppTitle);
            }

            using var httpResponse = await _httpClient.SendAsync(httpRequest, ct).ConfigureAwait(false);
            var responseString = await httpResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            if (!httpResponse.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"OpenRouter API Lỗi ({httpResponse.StatusCode}):\n{responseString}");
            }

            return ParseResponse(responseString, request.Model);
        }

        private static object BuildRequestBody(GatewayRequest request)
        {
            var messagesList = new List<object>();
            foreach (var m in request.Messages)
            {
                if (m.Role == "tool")
                {
                    messagesList.Add(new
                    {
                        role = "tool",
                        tool_call_id = m.ToolCallId,
                        name = m.Name,
                        content = m.Content?.ToString() ?? string.Empty
                    });
                }
                else if (m.Role == "assistant" && m.ToolCalls != null && m.ToolCalls.Count > 0)
                {
                    var tcList = new List<object>();
                    foreach (var tc in m.ToolCalls)
                    {
                        tcList.Add(new
                        {
                            id = tc.Id,
                            type = "function",
                            function = new
                            {
                                name = tc.Name,
                                arguments = tc.Arguments
                            }
                        });
                    }

                    messagesList.Add(new
                    {
                        role = "assistant",
                        content = m.Content?.ToString(),
                        tool_calls = tcList
                    });
                }
                else
                {
                    messagesList.Add(new
                    {
                        role = m.Role,
                        content = m.Content
                    });
                }
            }

            var bodyDict = new Dictionary<string, object?>
            {
                ["model"] = request.Model,
                ["temperature"] = request.Temperature,
                ["messages"] = messagesList
            };

            if (request.Tools != null && request.Tools.Count > 0)
            {
                var toolsList = new List<object>();
                foreach (var t in request.Tools)
                {
                    JsonElement schemaElem;
                    try
                    {
                        using var doc = JsonDocument.Parse(t.ParametersJsonSchema);
                        schemaElem = doc.RootElement.Clone();
                    }
                    catch
                    {
                        schemaElem = JsonDocument.Parse("{}").RootElement.Clone();
                    }

                    toolsList.Add(new
                    {
                        type = "function",
                        function = new
                        {
                            name = t.Name,
                            description = t.Description,
                            parameters = schemaElem
                        }
                    });
                }
                bodyDict["tools"] = toolsList;
                bodyDict["tool_choice"] = "auto";
            }
            else if (request.JsonMode)
            {
                bodyDict["response_format"] = new { type = "json_object" };
            }

            return bodyDict;
        }

        private static GatewayResponse ParseResponse(string responseString, string requestedModel)
        {
            using var doc = JsonDocument.Parse(responseString);
            var root = doc.RootElement;

            string content = string.Empty;
            string finishReason = string.Empty;
            List<GatewayToolCall>? toolCalls = null;

            if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var firstChoice = choices[0];
                if (firstChoice.TryGetProperty("finish_reason", out var fr))
                {
                    finishReason = fr.GetString() ?? string.Empty;
                }

                if (firstChoice.TryGetProperty("message", out var msg))
                {
                    if (msg.TryGetProperty("content", out var textElem) && textElem.ValueKind == JsonValueKind.String)
                    {
                        content = StripMarkdownFences(textElem.GetString() ?? string.Empty);
                    }

                    if (msg.TryGetProperty("tool_calls", out var tcArray) && tcArray.ValueKind == JsonValueKind.Array)
                    {
                        toolCalls = new List<GatewayToolCall>();
                        foreach (var tc in tcArray.EnumerateArray())
                        {
                            var tcId = tc.TryGetProperty("id", out var idElem) ? idElem.GetString() ?? "" : "";
                            string fnName = "";
                            string fnArgs = "";

                            if (tc.TryGetProperty("function", out var fn))
                            {
                                if (fn.TryGetProperty("name", out var fnNameElem)) fnName = fnNameElem.GetString() ?? "";
                                if (fn.TryGetProperty("arguments", out var fnArgsElem)) fnArgs = fnArgsElem.GetString() ?? "";
                            }

                            toolCalls.Add(new GatewayToolCall
                            {
                                Id = tcId,
                                Name = fnName,
                                Arguments = fnArgs
                            });
                        }
                    }
                }
            }

            int promptTokens = 0;
            int completionTokens = 0;
            if (root.TryGetProperty("usage", out var usage))
            {
                if (usage.TryGetProperty("prompt_tokens", out var pt)) promptTokens = pt.GetInt32();
                if (usage.TryGetProperty("completion_tokens", out var ct)) completionTokens = ct.GetInt32();
            }

            string modelUsed = requestedModel;
            if (root.TryGetProperty("model", out var modelElem) && modelElem.ValueKind == JsonValueKind.String)
            {
                var serverModel = modelElem.GetString();
                if (!string.IsNullOrWhiteSpace(serverModel)) modelUsed = serverModel;
            }

            return new GatewayResponse
            {
                Content = content,
                ToolCalls = toolCalls,
                PromptTokens = promptTokens,
                CompletionTokens = completionTokens,
                ModelUsed = modelUsed,
                FinishReason = finishReason
            };
        }

        public static string StripMarkdownFences(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var trimmed = text.Trim();
            var match = Regex.Match(trimmed, @"^```(?:json|markdown|xml|html)?\s*([\s\S]*?)\s*```$", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Groups[1].Value.Trim();
            }
            return trimmed;
        }
    }
}
