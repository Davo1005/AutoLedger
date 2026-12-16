# Verification and remaining work

| Scope | Result in the accepted local application |
| --- | --- |
| Acquisition and frozen FX | Reopening the card after adding the 410 quote retained the 400,000 AMD repair at its original 400 quote and the 15,500 USD landed cost. |
| Reservation, sale and payment | Simultaneous sales produced one sale. An 18,000 USD sale and 6,000 USD receipt yielded 2,500 USD profit and 12,000 USD due. |
| Permissions | Owner, sales and accountant views were exercised. A second dealership could read its own stock and could not retrieve the first dealership's card or export. |
| Languages | The same signed-in card and unsaved draft survived language changes. Armenian, English and Russian browser downloads matched their respective HTTP response bytes. |
| Automated backend | Seven unit tests and one PostgreSQL/HTTP integration scenario passed on the accepted build. |
| Restore | An isolated database restore reproduced the stock and sale totals. |

Run the tests in this checkout with `python demo.py test`. Its fresh-clone setup, seeded example, shutdown and reopen require a separate verification on the exported tree. The acceptance above describes the source release.

Next functional work includes CSV import preview and atomic commit, richer inventory metadata and correction records. Production rollout also requires authentication hardening, controlled operational backups, package review and installation testing on the target environment. Use synthetic records for this demo.
