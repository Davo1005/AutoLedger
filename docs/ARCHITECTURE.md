# Architecture and data model

The browser loads static HTML, CSS and JavaScript from the same origin as the ASP.NET Core API. The UI calls `/api/v1` with a session cookie. A CSRF token accompanies mutations. API handlers derive a dealership and role from the authenticated membership. EF Core writes to PostgreSQL and applies the included initial migration.

| Record | Identity and purpose |
| --- | --- |
| Member | A username identifies a password-hashed membership, tenant and role. |
| Vehicle | Tenant plus stock ID identifies the vehicle and its original USD purchase. |
| Cost entry | Each expense stores the original amount and currency, dated quote, source, rate and converted USD amount. |
| Exchange rate | Tenant, currency and date identify a quote in units of foreign currency per USD. |
| Reservation | Attached to a vehicle, with a UTC expiry. Release or sale closes an active reservation. |
| Sale | One sale per tenant and stock ID. Stores the sale price and landed cost at sale. |
| Receipt | Tenant, vehicle and request ID identify a payment against the sale. Retrying a payment preserves the original receipt. |
| Lead | Tenant and name identify a synthetic lead in the demo. |
| Ledger event | Records actor, tenant, subject, operation and UTC time. |

An acquisition plus its converted costs produces landed cost. Each expense is rounded once to cents. Gross profit is sale price less landed cost at sale. Receivable is sale price less recorded receipts. The vehicle lock and a unique sale key protect simultaneous sales. Tenant-specific foreign keys bind costs, reservations, sales and receipts to the same dealership.

Owners can update financial records. Sales staff can read stock and reserve or sell while cost and margin remain private. Accountants can review costs and export settlements. Local preview requests report browser activity separately from financial mutations. Synthetic data seeding is limited to Development.
