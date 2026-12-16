# AutoLedger 001 handoff

## Checked

Accepted release `342b9e2414174947a0878b7c02222d99` supplies the compiled browser assets for ticket `autoledger-001`.

The accepted application completed acquisition, frozen USD/AMD costs, reservation, sale, a receipt and CSV reconciliation. The example closed at 15,500 USD cost, 18,000 USD sale, 2,500 USD profit, 6,000 USD received and 12,000 USD due. The dealer switched between Armenian, English and Russian while keeping the same account, vehicle and draft. The [verification summary](qa/autoledger-001.md) records the role and tenant checks.

The [accepted-file manifest](docs/accepted-files.sha256) covers the supplied server source, migrations, browser source, locks, tests, marketing assets and compiled demo UI. Run `python demo.py verify` to check it in a fresh checkout.

## Open

The portable launcher and repository packaging require an independent clean-clone run. Security and access review of the export and external repository are separate acceptance steps. Production installation, recovery and release gates remain open.

## Next

Follow the [README](README.md) to start and seed a clean demo, run its tests, inspect the multilingual record, then stop and reopen the same data. The next ticket, `autoledger-002`, adds owner-only CSV acquisition import with preview and all-or-nothing commit.
