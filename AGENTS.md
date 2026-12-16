# AutoLedger development

Use C# and EF Core for the server, PostgreSQL for persistence and React with TypeScript for the browser. Start with the [data model](docs/ARCHITECTURE.md) and [acceptance summary](qa/autoledger-001.md).

Preserve tenant and role checks at each endpoint. Perform reservation, sale and receipt changes within the vehicle transaction. Keep the recorded exchange-rate source, date and value attached to each expense. Verify financial arithmetic with decimal values.

Cover Armenian, English and Russian for visible application strings and errors. Preserve customer-entered text, identifiers, URLs, session and draft values across language changes. Verify the machine CSV separately from localized downloads.

Run `python demo.py test` for server changes. For web changes run `npm ci` and `npm run build` from `web/`, and exercise the affected workflow in the browser. The [acceptance file list](docs/accepted-files.sha256) describes the original snapshot. Document intentional changes separately.

Keep credentials, generated keys, logs, database files and test outputs in ignored local storage. Stop checkout-owned processes after tests and preserve operator-owned sessions.
