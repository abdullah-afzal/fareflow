# FareFlow Design

FareFlow is a B2B booking platform for travel agents. Flights come first, then hotels, then packages.

## Goals
- Agents can search flights, select an offer, pay and book for their customers.
- Agents in different regions see prices in their own currency.
- Admins control markups, service charges and discounts through rules, without code changes.
- Agents can add their own markup for their customers.
- Airline fares in any supported currency are converted, with the original amount and exchange rate recorded.
- Agents pay by prepaid wallet, credit limit or card.
- Each airline integration is a separate, isolated project.
- Booking keeps working when search is under heavy load.
- Search and booking can be deployed as separate instances.
- Admins can report on searches, bookings, payments and failures.
- Hotels and packages can be added later.

## Non-goals (first version)
- Hotels and packages.
- Real airline or payment integrations (simulators only).
- Microservices.
- Cancellations, changes and loyalty points.
- A mobile app.

## Technology
- API: .NET 10 modular monolith.
- Agent portal: React with TypeScript (Vite).
- Offer cache: Redis. Local services run in Docker.

## Modules

| Module | Owns |
|---|---|
| Agents | Agencies, users, region, billing currency |
| Search | Offers cached in Redis, search logs |
| Booking | Bookings and their price snapshots |
| Pricing | Exchange rates, admin pricing rules, agent markups |
| Payments | Wallet, credit, card payments, ledger |
| Airline connectors | One project per airline behind a shared interface |
| Reporting | Admin reports |

## Module rules
- Modules talk only through public interfaces.
- A module never reads or writes another module's tables.
- Exception: Reporting reads read-only views published by each module.
- Only Search and Booking call airline connectors.

## Search flow
1. The agent portal sends a search request.
2. Search applies eligibility rules to choose airlines.
3. Eligible airline adapters are called in parallel with a timeout (starting at 5 seconds).
4. Results are combined. A failed airline does not fail the search.
5. Pricing converts and prices each fare, loading active rules once per search.
6. Offers are saved to Redis with a TTL, then returned to the portal.

Each offer stores the agent, airline code, airline fare key, original fare and currency, exchange rate, applied rules, price breakdown and expiry. The portal never receives internal cost or margin.

## Pricing

Admin rules have a type (markup, service charge or markdown), a fixed or percentage value, scopes (agent, airline, supplier, route; empty means all), validity dates, priority and a mode.

- **Add-on:** all matching add-ons of the same type are summed.
- **Exclusive:** replaces all other matching rules of that type.
- Between Exclusive rules, higher priority wins, then the more specific rule. Exact ties are rejected when saved.
- Percentages are calculated on the base fare and do not compound.
- A minimum price or maximum discount protects against loss.

Order:
1. Convert the airline fare to the agent's currency.
2. Add markup.
3. Subtract markdown.
4. Add service charges. This is the **amount the agent pays**.
5. Add the agent's own markup. This is the **customer price**.

The agent's markup is stored separately and is never charged to their wallet, credit or card.

## Sketch

```mermaid
flowchart LR
  Agent([Travel agent]) --> Portal[Agent portal, React]
  Admin([Admin]) --> AdminUI[Admin screens]
  Portal --> API
  AdminUI --> API

  subgraph API[FareFlow monolith, .NET]
    Agents
    Search
    Booking
    Pricing
    Payments
    Connectors[Airline adapters]
    Reporting

    Search -->|agent details| Agents
    Search -->|fares| Connectors
    Search -->|price offers| Pricing
    Booking -->|check agent| Agents
    Booking -->|get offer| Search
    Booking -->|reprice| Pricing
    Booking -->|reserve, capture, release| Payments
    Booking -->|hold and ticket| Connectors
  end

  Search -->|save and read offers| Redis[(Redis with replica)]
  API -->|each module, own schema| DB[(Database)]
  Booking -.->|snapshot of selected offer| DB
  Reporting -->|read-only views| DB
  Connectors --> Airlines[Airline simulators]
  Payments --> Gateway[Payment simulator]
```

## Booking flow
1. Get the offer from Search and check it belongs to this agent and has not expired.
2. Hold the seat with the airline and recheck the price. If it changed, reprice and ask the agent to accept.
3. Reserve the money.
4. Issue the ticket.
5. Capture the money and save the confirmed booking.

Booking saves its own snapshot of the offer. An idempotency key stops duplicate bookings.

If ticketing fails, release the money and the seat. If it times out, mark the booking `Pending` and check its status with the airline.

```mermaid
sequenceDiagram
    participant P as Agent portal
    participant S as Search
    participant A as Airline adapters
    participant R as Redis
    participant B as Booking

    P->>S: Search request
    S->>S: Apply eligibility rules
    par All eligible airlines
        S->>A: Search
        A-->>S: Fares
    end
    S->>S: Convert currency, add markup and charges
    S->>R: Save offers with TTL
    S-->>P: Offers
    P->>B: Book (offer key)
    B->>R: GetOffer(offer key, agent)
    B->>A: Recheck price, hold seat, ticket
    B-->>P: Confirmed ticket
```

## Three things to prove

| Claim | Test | Passes if |
|---|---|---|
| Booking survives heavy search load | Run 100 searches per booking under load | 95% of bookings finish within 1 second |
| Money is never spent twice | Send simultaneous bookings against a balance that covers only one | Exactly one succeeds |
| A slow or failed airline never loses a booking or money | Make the simulator time out during ticketing | The booking stays `Pending`, then resolves to the correct result |

## Risks and open questions
- Redis: single instance for development; replica with automatic failover in production.
- Selected offers are saved to the database, so bookings in progress don't depend on Redis.
- If Redis is down, new bookings are refused with a clear message.
- Should service charges and markdowns support Exclusive mode? Assumed yes.
- What are the airline eligibility rules?