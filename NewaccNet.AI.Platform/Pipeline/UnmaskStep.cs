using System.Threading;
using System.Threading.Tasks;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class UnmaskStep
    {
        public Task<bool> ExecuteAsync<TOut>(AiPipelineContext ctx, ref TOut? value, CancellationToken ct)
        {
            if (ctx.MaskTokensToOriginal.Count == 0)
            {
                return Task.FromResult(true);
            }

            // Unmask trong raw output
            foreach (var kvp in ctx.MaskTokensToOriginal)
            {
                if (ctx.RawOutput.Contains(kvp.Key))
                {
                    ctx.RawOutput = ctx.RawOutput.Replace(kvp.Key, kvp.Value);
                }
            }

            // Unmask nếu TOut là string
            if (value is string strVal)
            {
                foreach (var kvp in ctx.MaskTokensToOriginal)
                {
                    if (strVal.Contains(kvp.Key))
                    {
                        strVal = strVal.Replace(kvp.Key, kvp.Value);
                    }
                }
                value = (TOut)(object)strVal;
            }

            // Unmask trong các suggestion sink nếu có
            if (ctx.Suggestions != null)
            {
                foreach (var s in ctx.Suggestions.GetAll())
                {
                    foreach (var kvp in ctx.MaskTokensToOriginal)
                    {
                        if (!string.IsNullOrEmpty(s.Value) && s.Value.Contains(kvp.Key))
                        {
                            s.Value = s.Value.Replace(kvp.Key, kvp.Value);
                        }
                        if (!string.IsNullOrEmpty(s.Reason) && s.Reason.Contains(kvp.Key))
                        {
                            s.Reason = s.Reason.Replace(kvp.Key, kvp.Value);
                        }
                    }
                }
            }

            return Task.FromResult(true);
        }
    }
}
