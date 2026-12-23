# GraphQL discovery spike

Updated 23 December 2026

## Adopted scope

Roar now has a supported read-only Hot Chocolate endpoint at `/graphql`. It is enabled by default and can be disabled with `GraphQL:Enabled=false`. Discovery in the React app uses this endpoint. Checkout and all other writes remain REST-only.

The `discovery` field calls the same `IAvailabilityService` contract as `GET /api/explore`, applies `skip`/`first` pagination with a maximum page size of 20, and exposes availability slots without persistence or HTTP concerns in the schema types.

Start the API normally, or disable GraphQL for diagnosis with:

```sh
GraphQL__Enabled=false dotnet run --project Roar.Web/Roar.Web.csproj
```

### Compact mobile query

```graphql
query MobileDiscovery($day: String!) {
	discovery(day: $day, skip: 0, first: 3) {
		items {
			id
			name
			times { time remaining offer }
		}
	}
}
```

### Rich desktop query

```graphql
query DesktopDiscovery($day: String!) {
	discovery(day: $day, skip: 0, first: 10) {
		totalCount
		items {
			id
			name
			area
			cuisine
			price
			image
			description
			rating
			reviewCount
			demand
			times { time remaining offer }
		}
	}
}
```

## Evidence and decision

- GraphQL gives the mobile client a materially smaller response shape without adding another REST view model.
- The resolver still loads the complete discovery service result before field projection. With the current Mongo implementation that means the same four database reads as REST: one slot-range read and one review read for each of the three venues. It does not reduce database work and does not need batching yet.
- The layer adds a server dependency, schema types, typed client boundary and an integration-test path. The current schema exposes only public discovery data and has no mutation root. Before private restaurant data is added, require persisted first-party operations or explicit cost limits, a reduced request-size limit, an introspection policy, monitoring and field or endpoint authorization.
- A generated client would be appropriate if adopted; keep handwritten transport calls out of feature components and generate operation/result types into the existing `api/` boundary.

Decision: adopt GraphQL for the bounded public discovery and availability read layer. Keep REST as the compatibility path and for every write. Do not expand GraphQL into bookings or restaurant management until venue-scoped authentication and the production controls above are in place. Runtime latency comparison is still blocked until the Mongo-backed Docker environment is available.
