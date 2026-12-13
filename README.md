# AI Document Search

Конзолно приложение за Windows и .NET 10 за търсене на фрази в TXT и PDF документи.

```powershell
dotnet run --project AI_Document_Search -c Release
```

## Azure OCR с Microsoft Entra ID

В [appsettings.json](AI_Document_Search/appsettings.json) попълнете `AzureDocumentIntelligence.Endpoint` с адреса на ресурса, например `https://my-resource.cognitiveservices.azure.com/`. Entra ID изисква персонализирания поддомейн на ресурса. Дайте на самоличността роля `Cognitive Services User` върху този ресурс. [Документация на Azure Document Intelligence](https://learn.microsoft.com/en-us/azure/ai-services/document-intelligence/versioning/sdk-overview-v4-0?tabs=csharp#use-a-microsoft-entra-token-credential)

- За вход с потребителски акаунт изпълнете `az login`. Оставете `ClientId` и `ClientSecret` празни. Ако работите с конкретен tenant, попълнете `TenantId` и изпълнете `az login --tenant <TenantId>`.
- За вход с регистрирано Entra приложение попълнете `TenantId` и `ClientId`. Задайте стойността на тайната (secret value) в `AZURE_CLIENT_SECRET` или в `AzureDocumentIntelligence.ClientSecret` в локален файл `AI_Document_Search/appsettings.Local.json`, който Git игнорира.

Настройките от `appsettings.Local.json` имат предимство пред `appsettings.json`. Непразните променливи `DOCUMENTINTELLIGENCE_ENDPOINT`, `AZURE_TENANT_ID`, `AZURE_CLIENT_ID` и `AZURE_CLIENT_SECRET` имат най-висок приоритет. За TXT файлове не е необходим вход.

## Измерване на търсенето

[BenchmarkDotNet](https://benchmarkdotnet.org/articles/features/baselines.html) измерва последователния режим и паралелните режими със степени 2, 4 и 8 върху едни и същи синтетични документи от 32 768 и 8 388 608 символа. Преди измерването всяка конфигурация се проверява спрямо очаквания брой съвпадения. Измерва се извикването на услугата за търсене върху вече зареден текст. OCR и четенето на файлове са извън измерването.

```powershell
dotnet run --project AI_Document_Search.Benchmarks -c Release -- --filter '*' --job Short --warmupCount 4 --iterationCount 10 --iterationTime 150
```

Във Visual Studio изберете **Release** от лентата с инструменти. В **Solution Explorer** щракнете с десен бутон върху **AI_Document_Search.Benchmarks** и изберете **Set as Startup Project**, след което натиснете **Ctrl+F5**.

Подробният отчет се записва в `BenchmarkDotNet.Artifacts/results/`. Колоната `Ratio` показва отношението на времето към последователния режим. Стойност под 1 означава по-бързо търсене.

### Измерени резултати

Средно време за едно търсене в Release на Intel Core i7-12700H с .NET 10.0.15.

| Символи | Последователно | Степен 2 | Степен 4 | Степен 8 |
|---:|---:|---:|---:|---:|
| 32 768 | 6,96 µs | 7,40 µs | 7,09 µs | 5,15 µs |
| 8 388 608 | 1,377 ms | 0,759 ms | **0,461 ms** | 0,784 ms |

При големия текст степен 4 е около 3 пъти по-бърза от последователния режим. Малкият текст се побира в един блок, затова всяка конфигурация обработва само една задача за търсене.
