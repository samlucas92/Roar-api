# Roar API

ASP.NET Core and MongoDB backend for the Roar Swansea restaurant-booking pilot. The sibling `../RoarApp` repository contains the React client.

## Projects

- `Roar/` — domain models, rules and service contracts with no ASP.NET Core or MongoDB dependency.
- `Roar.Web/` — controllers, HTTP view models, request identity, Google OAuth and the GraphQL boundary.
- `Roar.Mongo/` — MongoDB persistence mapping and implementations for discovery, booking, clashes, reviews and offers.
- `Roar.Tests/` — NUnit unit and API-host integration tests.

`Roar.slnx` is the build entry point. The read-only `/graphql` endpoint serves bounded discovery and availability queries; booking and restaurant-management writes remain REST endpoints under `/api`.

## Validate

```sh
dotnet restore Roar.slnx
dotnet build Roar.slnx --no-restore
dotnet test Roar.slnx --no-build
```

Set `ROAR_TEST_MONGO_CONNECTION` to an isolated MongoDB connection string to include the legacy-document and simultaneous-checkout persistence tests. They are skipped when it is absent.

## Run the full stack

With this repository and `RoarApp` checked out as siblings:

```sh
docker compose up --build -d
curl --fail http://localhost:8080/api/health
```

Open `http://localhost:8080`. `docker compose down` stops the stack while retaining the named MongoDB volume.

Optional Google credentials are read from `ROAR_GOOGLE_CLIENT_ID` and `ROAR_GOOGLE_CLIENT_SECRET`. The local callback is `http://localhost:8080/api/account/google/callback`.

See `docs/graphql-spike.md` for the adopted GraphQL scope and sample operations.
