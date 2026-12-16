# AutoLedger 002 handoff

## Checked

Ticket `autoledger-002` supplies the owner-only vehicle import at `/?view=import`. Accepted release `91d4d2b432fa43c78ac21099f19c138d` supplies the compiled UI and its [sample CSV](web/public/examples/vehicle-import-review.csv).

The accepted import build passed 14 unit tests and one PostgreSQL/HTTP integration scenario. A dealer reviewed the same file in Armenian, English and Russian. The rejected file saved zero vehicles. Confirming a corrected two-row file saved exactly two vehicles once. The [import verification summary](qa/autoledger-002.md) covers the browser journey and duplicate retry.

On the installed release, a mixed preview kept inventory at 26 and saved zero. `AL-DEMO-001` retained one sale, 15,500 USD landed cost, 18,000 USD sale price, 2,500 USD gross profit, 6,000 USD received and 12,000 USD due. See the [sanitized installed readback](qa/autoledger-002-live.json).

The preceding `autoledger-001` checkout passed an independent clean clone, start, seed, tests, stop and wake with the same data. Its [settlement verification summary](qa/autoledger-001.md) covers the original role, tenant and language checks.

The [accepted-file manifest](docs/accepted-files.sha256) covers the supplied server source, migrations, browser source, locks, tests, marketing assets and compiled demo UI. Run `python demo.py verify` to check it in a fresh checkout.

## Open

The exported import revision requires its own independent clean-clone test and review of the changes. Production installation, recovery and release gates remain open.

## Next

Follow the [README](README.md) to start the demo, run the import preview and commit a corrected file. The product backlog includes inventory metadata, stock search and correction history.
