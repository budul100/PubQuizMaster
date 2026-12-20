# PubQuizMaster

[![Build](https://github.com/budul100/PubQuizMaster/actions/workflows/build.yml/badge.svg)](https://github.com/budul100/PubQuizMaster/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/github/license/budul100/PubQuizMaster)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)

Self-hosted web application to run pub quiz nights: manage teams, score live on the scorers' phones and fill the result slides of your presentation.

Companion of [PubQuizCreator](https://github.com/budul100/PubQuizCreator), whose JSON export provides the questions.

## Features

| Area                | Description                                                                                                                                         |
| ------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| Search              | Search across quiz nights and teams (Ctrl+K).                                                                                                       |
| Quiz Nights         | Plan ahead, activate on the night, complete afterwards. Past nights stay open for viewing. Rounds are started one by one, one of them is the final. |
| Check-in            | Register teams ahead of the night. Teams without a handed-in sheet are removed when the first round starts.                                         |
| Scorer Stations     | Tokenized URL per station, handed out as QR code. Scorers log in on their phone without an account, can practice on a sample round and see the teams of their station. Each scorer chooses to score by question or by team and may switch at any time, open answers are pointed out at the end. The page follows the language of the device (English, German). The host sees every station live. |
| Team Management     | Fuzzy matching against the roster avoids duplicates. Teams are renamed inline, renaming to an existing name offers a merge.                         |
| Standings           | Leaderboard by total, average or number of nights with competition ranking, team history charts, difficulty per night and a matrix per round for corrections. |
| Presentation Export | Fills the result slides of your PowerPoint template per round and hands the file back to the browser.                                               |
| Historic Import     | Idempotent Excel import of aggregated results from previous seasons.                                                                                |

## Technology Stack

| Component | Technology                                                      |
| --------- | --------------------------------------------------------------- |
| Framework | ASP.NET Core 10 / Blazor Server, charts as plain SVG            |
| Database  | PostgreSQL via EF Core (Npgsql)                                 |
| Auth      | Cookie authentication, single admin password, rate-limited login |
| Documents | DocumentFormat.OpenXml (PPTX), ClosedXML (XLSX), QRCoder        |
| Tests     | xUnit v3 on Microsoft.Testing.Platform                          |
| Container | Docker / Docker Compose                                         |
| Registry  | GitHub Container Registry (ghcr.io)                             |

## Project Layout

```text
PubQuizMaster.Core       Models, records, enums, ranking and distribution logic
PubQuizMaster.Data       AppDbContext, EF Core migrations
PubQuizMaster.Services   Quiz, station, scorer, team, standings, import and export services
PubQuizMaster.Web        Blazor Server UI, pages, components, login
PubQuizMaster.Tests      xUnit v3 tests
```

## Deployment

### Prerequisites

- Docker and Docker Compose installed on the host
- An external Docker network for the reverse proxy
- A reverse proxy that forwards WebSocket upgrades and has generous read timeouts (Blazor Server keeps one circuit per browser tab)

### Services

Use [docker-compose.yml](docker-compose.yml) as the template for your server. It runs the web app next to a PostgreSQL container, the database stays on an internal network.

Every push to `main` runs the `Build Docker Image` workflow, which pushes the image to `ghcr.io/budul100/pubquizmaster` and deploys it (see [deploy-standard.md](.github/deploy-standard.md)).

### Configuration

All settings can be supplied as environment variables with the double-underscore notation (`Auth__AdminPassword`).

| Key                         | Required    | Description                                                                                  |
| --------------------------- | ----------- | -------------------------------------------------------------------------------------------- |
| `ConnectionStrings:Default` | yes         | PostgreSQL connection string                                                                 |
| `Auth:AdminPassword`        | yes         | Password of the single admin account, the app does not start without it                      |
| `Database:MigrateOnStartup` | no          | Applies pending migrations on start, take a backup before updating                           |
| `DataProtection:KeyPath`    | no          | Directory for the key ring (mounted volume), otherwise logins are lost on every restart      |
| `ReverseProxy:Enabled`      | no          | Enables forwarded header processing, set it behind nginx, Traefik or similar                 |
| `ReverseProxy:KnownNetworks` | conditional | CIDR ranges of trusted proxies, required if `ReverseProxy:Enabled` is true                  |
| `ReverseProxy:KnownProxies` | conditional | Individual proxy IP addresses, alternative to `KnownNetworks`                                |
| `Export:MaxFileSizeMb`      | no          | Upload limit for presentation templates, defaults to 50                                      |

The reverse proxy settings fail closed on purpose: trusting every sender would let clients spoof `X-Forwarded-For` and bypass the login rate limiter.

The runtime image needs ICU (the default Debian based `aspnet` image has it), because team names are sorted with German collation.

### Start

```bash
docker compose pull
docker compose up -d
```

## PowerPoint Template

Upload your own `.pptx`, `.ppsx` or `.potx` when exporting a round. The names of the slides and shapes the export looks for are configured in **Settings**, an empty field uses the default (the defaults expect a German template). Missing slides or shapes are reported instead of failing, so an incomplete template still produces a usable deck.

The winners of a round (`RoundFirst`) and the podium of the final share one layout: the shapes `Team1` to `Team5` and `Points`. The podium is a single hidden template slide (`AllPodium`) with the additional shape `Title`. The final export copies it for third place, second place and the winners with the texts `TitlePodiumThird`, `TitlePodiumSecond` and `TitlePodiumFirst` (default `Platz 3`, `Platz 2`, `Platz 1`) in the shape `Title`, places without a team get no copy.

## Build and Test

Prerequisites: .NET 10 SDK (version pinned in `global.json`), Docker Desktop and `dotnet-ef` 10.x (`dotnet tool update --global dotnet-ef`).

Start PostgreSQL and configure the secrets (the app refuses to start without an admin password):

```bash
docker compose -f docker-compose.dev.yml up -d
cd PubQuizMaster.Web
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5434;Database=pubquizmaster;Username=pubquizmaster;Password=dev"
dotnet user-secrets set "Auth:AdminPassword" "dev"
```

Apply the migrations and run the app:

```bash
dotnet ef database update -p ../PubQuizMaster.Data -s .
dotnet run
```

Run the tests (the service tests start a PostgreSQL container via Testcontainers):

```bash
dotnet test
```

## License

This project is licensed under the [MIT License](LICENSE).
