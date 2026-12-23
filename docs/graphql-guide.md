# GraphQL in Roar — a beginner’s guide

Updated 23 December 2026

## The short version

GraphQL is another way for the frontend to ask the backend for data.

With a normal REST request, the frontend calls a URL such as `GET /api/explore` and the backend decides the complete response shape. With GraphQL, the frontend sends a query to one URL, `/graphql`, and lists the exact fields it needs.

Roar uses GraphQL for one read-only job: discovering restaurants and their available times. It does **not** use GraphQL to create, cancel or manage bookings. Those actions remain REST requests under `/api`.

```mermaid
flowchart LR
	A[React discovery page] --> B[POST /graphql]
	B --> C[Vercel rewrite]
	C --> D[Render API]
	D --> E[Hot Chocolate]
	E --> F[DiscoveryQuery]
	F --> G[IAvailabilityService]
	G --> H[MongoAvailabilityService]
	H --> I[(MongoDB)]
	I --> H --> G --> F --> E --> A
```

## Why Roar has both GraphQL and REST

They solve slightly different problems here:

| Job | Protocol | Reason |
| --- | --- | --- |
| Search restaurants and available times | GraphQL | The client can request a compact or detailed result using the same endpoint. |
| Create or cancel a booking | REST | These are controlled actions with clear HTTP outcomes such as `204`, `409` and validation errors. |
| Account registration and sign-in | REST | Authentication actions are explicit endpoints and set secure cookies. |
| Restaurant dashboard writes | REST | The pilot keeps all private or state-changing operations out of GraphQL. |

This is deliberately a small GraphQL layer, not a rewrite of the whole API.

## The query Roar sends

The React app currently sends this operation:

```graphql
query Discovery($day: String!, $skip: Int!, $first: Int!) {
	discovery(day: $day, skip: $skip, first: $first) {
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
			times {
				time
				remaining
				offer
			}
		}
	}
}
```

It sends the values separately:

```json
{
	"day": "2027-01-15",
	"skip": 0,
	"first": 20
}
```

The important pieces are:

- `query Discovery` gives this operation a useful name.
- `$day`, `$skip` and `$first` declare variables. The `!` means the value is required.
- `discovery(...)` is the server field being called.
- The nested block is the selection set: only those fields are returned.
- `times` is nested because each restaurant has a list of availability slots.

GraphQL field names are case-sensitive. Hot Chocolate converts the C# property `ReviewCount` into the GraphQL field `reviewCount`.

## A typical response

The response is JSON under a `data` property:

```json
{
	"data": {
		"discovery": {
			"items": [
				{
					"id": "fig",
					"name": "Fig & Field",
					"area": "Uplands",
					"times": [
						{
							"time": "19:00",
							"remaining": 4,
							"offer": null
						}
					]
				}
			]
		}
	}
}
```

GraphQL can return HTTP `200` and still include an `errors` array. Roar’s frontend helper treats either a failed HTTP response or GraphQL errors as an application error.

## What happens in the backend

The endpoint is registered in `Roar.Web/Program.cs`:

```csharp
var graphQlEnabled = builder.Configuration.GetValue("GraphQL:Enabled", true);
if (graphQlEnabled)
	builder.Services.AddGraphQLServer().AddQueryType<DiscoveryQuery>();

if (graphQlEnabled)
	app.MapGraphQL("/graphql");
```

Hot Chocolate is the .NET GraphQL server library. It examines the public methods and result records in `Roar.Web/GraphQL/DiscoveryQuery.cs` and builds the schema.

`DiscoveryQuery.DiscoveryAsync` then:

1. Rejects a negative `skip` or a `first` value outside 1–20.
2. Calls the shared `IAvailabilityService` contract.
3. Receives the same domain result used by the REST discovery endpoint.
4. Applies pagination with `Skip` and `Take`.
5. Maps the domain objects into GraphQL response records.
6. Lets Hot Chocolate return only the fields selected by the client.

The resolver does not directly use MongoDB. That separation matters: HTTP and GraphQL code stay in `Roar.Web`, while the implementation in `Roar.Mongo` owns persistence.

## What happens in the frontend

The relevant files in `RoarApp` are:

- `src/api/graphql.ts` — the generic HTTP transport for `/graphql`.
- `src/api/discovery.ts` — the discovery query, its TypeScript result shape and the mapping into frontend types.
- `src/features/discovery/DiscoveryPage.tsx` — renders the result without knowing whether it came from GraphQL or REST.

The transport sends this envelope:

```json
{
	"query": "query Discovery ...",
	"variables": {
		"day": "2027-01-15",
		"skip": 0,
		"first": 20
	}
}
```

In production, the browser calls the Vercel site’s `/graphql` URL. The rule in `RoarApp/vercel.json` forwards that request to the Render API, so the browser does not need to know any credentials or backend secrets.

## Pagination and safety limits

`skip` says how many restaurants to move past. `first` says how many to return.

Examples:

- First page: `skip: 0, first: 10`
- Second page: `skip: 10, first: 10`
- Invalid: `first: 100` — Roar rejects anything above 20.

The endpoint currently exposes only fictional, public discovery data. It has no mutation root. Before private restaurant data is ever exposed, the schema needs venue-scoped authorisation, query-cost controls, monitoring and a deliberate introspection policy.

## Test it yourself

With the API running locally on port 5090:

```sh
curl --fail http://127.0.0.1:5090/graphql \
	-H 'Content-Type: application/json' \
	--data '{"query":"query($day:String!){discovery(day:$day,skip:0,first:3){totalCount items{id name times{time remaining offer}}}}","variables":{"day":"2027-01-15"}}'
```

Against the deployed site, use the Vercel URL so the same proxy path is tested:

```sh
curl --fail https://YOUR-VERCEL-SITE.vercel.app/graphql \
	-H 'Content-Type: application/json' \
	--data '{"query":"query($day:String!){discovery(day:$day,skip:0,first:3){totalCount items{id name}}}","variables":{"day":"2027-01-15"}}'
```

Use a future date that Roar accepts. If you set `GraphQL__Enabled=false` in Render, `/graphql` is not mapped.

## Adding a field later

Suppose you want to return a restaurant phone number:

1. Add it to the appropriate domain/read model in `Roar`.
2. Populate it in the `Roar.Mongo` availability service.
3. Add it to `DiscoveryVenue` and its mapping in `DiscoveryQuery.cs`.
4. Request it in the query in `RoarApp/src/api/discovery.ts`.
5. Add it to the TypeScript result interface and frontend mapping.
6. Update the GraphQL integration test.

Adding a field on the server does not automatically send it to the browser. The client must select it.

## Common misunderstandings

**Does GraphQL replace MongoDB?**  
No. GraphQL is the API language between React and ASP.NET Core. MongoDB remains the database.

**Does GraphQL make the database query smaller?**  
Not currently. The resolver loads the complete discovery service result and Hot Chocolate shapes the response afterwards. It reduces response fields, but the current MongoDB work is the same as REST.

**Can the frontend access any database field it wants?**  
No. It can request only fields present in the GraphQL schema.

**Where do I add a booking mutation?**  
Nowhere for the pilot. Booking writes intentionally stay in the existing REST controllers.

**Can GraphQL see Render environment variables?**  
Only backend code can read them. They are never exposed simply because GraphQL is enabled.

## Useful code and references

- Roar resolver: `Roar.Web/GraphQL/DiscoveryQuery.cs`
- API registration: `Roar.Web/Program.cs`
- Frontend query: `RoarApp/src/api/discovery.ts`
- Frontend transport: `RoarApp/src/api/graphql.ts`
- Technical evaluation: `docs/graphql-spike.md`
- [Hot Chocolate documentation](https://chillicream.com/docs/hotchocolate)
