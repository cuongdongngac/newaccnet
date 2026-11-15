using System.Threading;
using System.Threading.Tasks;

namespace NewaccNet.AI.Platform.Gateway
{
    internal interface IAiGateway
    {
        Task<GatewayResponse> SendAsync(GatewayRequest request, CancellationToken ct = default);
    }
}
