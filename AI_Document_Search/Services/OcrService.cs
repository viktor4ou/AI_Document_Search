using AI_Document_Search.Models;
using Azure;
using Azure.AI.DocumentIntelligence;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;

namespace AI_Document_Search.Services;

public sealed class OcrService(DocumentIntelligenceClient? client = null, int maxConcurrentRequests = 2) : IDisposable
{
    private readonly Lazy<DocumentIntelligenceClient> _client = new(() => client ?? CreateClient());
    private readonly SemaphoreSlim _slots = new(maxConcurrentRequests, maxConcurrentRequests);

    public async Task<ExtractedDocument> ExtractPdfAsync(
        string filePath, CancellationToken cancellationToken = default)
    {
        await _slots.WaitAsync(cancellationToken);
        try
        {
            var ocrClient = _client.Value;
            var pdf = await File.ReadAllBytesAsync(filePath, cancellationToken);
            var operation = await ocrClient.AnalyzeDocumentAsync(
                WaitUntil.Completed, "prebuilt-read", BinaryData.FromBytes(pdf), cancellationToken);

            return new ExtractedDocument(filePath, operation.Value.Content);
        }
        catch (RequestFailedException ex)
        {
            throw new IOException($"Azure OCR не успя (HTTP {ex.Status}, {ex.ErrorCode ?? "няма код"}).", ex);
        }
        catch (CredentialUnavailableException ex)
        {
            throw new IOException("Azure CLI не предостави Entra ID токен. Проверете инсталацията и изпълнете az login.", ex);
        }
        catch (AuthenticationFailedException ex)
        {
            throw new IOException("Entra ID не издаде токен за Azure OCR. Проверете самоличността и настройките.", ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new IOException("Azure OCR не отговори навреме.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new IOException("Неуспешна връзка с Azure OCR.", ex);
        }
        catch (AggregateException ex) when (ex.Flatten().InnerExceptions.All(
            e => e is RequestFailedException or HttpRequestException or OperationCanceledException))
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new IOException("Azure OCR е недостъпен след повторни опити.", ex);
        }
        finally
        {
            _slots.Release();
        }
    }

    private static DocumentIntelligenceClient CreateClient()
    {
        using var configuration = new ConfigurationManager();
        try
        {
            configuration.SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json")
                .AddJsonFile("appsettings.Local.json", optional: true);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidOperationException("Проверете JSON формата на appsettings.json и appsettings.Local.json.", ex);
        }

        var section = configuration.GetSection("AzureDocumentIntelligence");

        var endpoint = ReadSetting(section, "Endpoint", "DOCUMENTINTELLIGENCE_ENDPOINT");

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "За PDF задайте AzureDocumentIntelligence:Endpoint в appsettings.json с HTTPS адреса на azure ресурса.");
        }

        var tenantId = ReadSetting(section, "TenantId", "AZURE_TENANT_ID");
        var clientId = ReadSetting(section, "ClientId", "AZURE_CLIENT_ID");
        var clientSecret = ReadSetting(section, "ClientSecret", "AZURE_CLIENT_SECRET");

        var credential = CreateCredential(tenantId, clientId, clientSecret);

        var options = new DocumentIntelligenceClientOptions
        {
            Retry = { Mode = RetryMode.Exponential, MaxRetries = 3, Delay = TimeSpan.FromSeconds(1) }
        };
        return new DocumentIntelligenceClient(uri, credential, options);
    }

    private static TokenCredential CreateCredential(string? tenantId, string? clientId, string? clientSecret)
    {
        if ((clientId is not null || clientSecret is not null) &&
            (tenantId is null || clientId is null || clientSecret is null))
            throw new InvalidOperationException("За Entra ID приложение задайте TenantId, ClientId и ClientSecret.");

        try
        {
            return clientId is null
                ? new AzureCliCredential(new AzureCliCredentialOptions { TenantId = tenantId })
                : new ClientSecretCredential(tenantId, clientId, clientSecret);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException("Проверете стойностите на TenantId и ClientId за Entra ID.", ex);
        }
    }

    private static string? ReadSetting(IConfiguration section, string key, string environmentVariable)
    {
        var value = Environment.GetEnvironmentVariable(environmentVariable);
        if (string.IsNullOrWhiteSpace(value))
            value = section[key];
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public void Dispose() => _slots.Dispose();
}
