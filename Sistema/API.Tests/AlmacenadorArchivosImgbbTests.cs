using System.Net;
using ARJE.Api.Servicios;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ARJE.Api.Tests;

public class AlmacenadorArchivosImgbbTests
{
    [Fact]
    public async Task BorrarArchivo_llama_a_la_delete_url_persistida()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        var almacenador = CrearAlmacenador(handler);

        await almacenador.BorrarArchivo("evidencias", "https://ibb.co/delete/abc123");

        var request = Assert.Single(handler.RequestesRecibidas);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://ibb.co/delete/abc123", request.RequestUri!.ToString());
    }

    [Fact]
    public async Task BorrarArchivo_no_hace_ninguna_llamada_si_no_hay_delete_url()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        var almacenador = CrearAlmacenador(handler);

        await almacenador.BorrarArchivo("evidencias", string.Empty);

        Assert.Empty(handler.RequestesRecibidas);
    }

    [Fact]
    public async Task BorrarArchivo_no_hace_ninguna_llamada_si_la_ruta_es_null()
    {
        // Caso real: una Evidencia de tipo Audio nunca tuvo archivo ni delete_url.
        var handler = new RecordingHandler(HttpStatusCode.OK);
        var almacenador = CrearAlmacenador(handler);

        await almacenador.BorrarArchivo("evidencias", null);

        Assert.Empty(handler.RequestesRecibidas);
    }

    [Fact]
    public async Task BorrarArchivo_no_lanza_excepcion_si_la_llamada_remota_falla()
    {
        var handler = new RecordingHandler(HttpStatusCode.InternalServerError);
        var almacenador = CrearAlmacenador(handler);

        var excepcion = await Record.ExceptionAsync(
            () => almacenador.BorrarArchivo("evidencias", "https://ibb.co/delete/abc123"));

        Assert.Null(excepcion);
        Assert.Single(handler.RequestesRecibidas);
    }

    private static AlmacenadorArchivosImgbb CrearAlmacenador(RecordingHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var factory = new FakeHttpClientFactory(httpClient);
        var configuration = new ConfigurationBuilder().Build();
        return new AlmacenadorArchivosImgbb(factory, configuration, NullLogger<AlmacenadorArchivosImgbb>.Instance);
    }

    private sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _client;
        public FakeHttpClientFactory(HttpClient client) => _client = client;
        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        public List<HttpRequestMessage> RequestesRecibidas { get; } = new();

        public RecordingHandler(HttpStatusCode statusCode) => _statusCode = statusCode;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestesRecibidas.Add(request);
            return Task.FromResult(new HttpResponseMessage(_statusCode));
        }
    }
}
