using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Opc.Ua;
using Opc.Ua.Bindings;
using Opc.Ua.Security.Certificates;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// An OPC UA server on a free local port that answers GetEndpoints and refuses everything else, as a Local
/// Discovery Server does. It speaks the real protocol, so the tests need no hook in the production code.
/// </summary>
internal sealed class FakeDiscoveryServer : ITransportListenerCallback, IDisposable
{
    public const string ApplicationUri = "urn:test:UALocalDiscoveryServer";

    private readonly TcpTransportListener _listener = new();
    private readonly EndpointDescriptionCollection _endpoints;
    private readonly X509Certificate2 _certificate = SelfSigned();

    public FakeDiscoveryServer(ApplicationType applicationType = ApplicationType.DiscoveryServer)
    {
        EndpointUrl = $"opc.tcp://127.0.0.1:{FreePort()}";
        _endpoints =
        [
            new EndpointDescription
            {
                EndpointUrl = EndpointUrl,
                SecurityMode = MessageSecurityMode.None,
                SecurityPolicyUri = SecurityPolicies.None,
                Server = new ApplicationDescription
                {
                    ApplicationUri = ApplicationUri,
                    ApplicationType = applicationType
                }
            }
        ];

        _listener.Open(
            new Uri(EndpointUrl),
            new TransportListenerSettings
            {
                Descriptions = _endpoints,
                Configuration = EndpointConfiguration.Create(),
                // The listener looks the certificate up even for a channel without security.
                ServerCertificateTypesProvider = new CertificateTypesProvider(new ApplicationConfiguration
                {
                    SecurityConfiguration = new SecurityConfiguration
                    {
                        ApplicationCertificates = [new CertificateIdentifier(_certificate)]
                    }
                }),
                NamespaceUris = new NamespaceTable(),
                Factory = EncodeableFactory.GlobalFactory
            },
            this);
    }

    public string EndpointUrl { get; }

    public IAsyncResult BeginProcessRequest(
        string channelId, EndpointDescription endpoint, IServiceRequest request, AsyncCallback callback, object state)
    {
        IServiceResponse response = request is GetEndpointsRequest
            ? new GetEndpointsResponse { Endpoints = _endpoints }
            : new ServiceFault { ResponseHeader = { ServiceResult = StatusCodes.BadServiceUnsupported } };
        response.ResponseHeader.RequestHandle = request.RequestHeader.RequestHandle;
        response.ResponseHeader.Timestamp = DateTime.UtcNow;

        var done = new TaskCompletionSource<IServiceResponse>(state);
        done.SetResult(response);
        callback(done.Task);
        return done.Task;
    }

    public IServiceResponse EndProcessRequest(IAsyncResult result) => ((Task<IServiceResponse>)result).Result;

    public bool TryGetSecureChannelIdForAuthenticationToken(NodeId authenticationToken, out uint channelId)
    {
        channelId = 0;
        return false;
    }

    public void ReportAuditOpenSecureChannelEvent(
        string globalChannelId, EndpointDescription endpointDescription, OpenSecureChannelRequest request,
        X509Certificate2 clientCertificate, Exception exception)
    {
    }

    public void ReportAuditCloseSecureChannelEvent(string globalChannelId, Exception exception)
    {
    }

    public void ReportAuditCertificateEvent(X509Certificate2 clientCertificate, Exception exception)
    {
    }

    public void Dispose()
    {
        _listener.Dispose();
        _certificate.Dispose();
    }

    private static X509Certificate2 SelfSigned()
    {
        using var key = RSA.Create(2048);
        return new CertificateRequest("CN=FakeDiscoveryServer", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }
}
