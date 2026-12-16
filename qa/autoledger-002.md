# Vehicle import verification

The accepted local application exercised an owner-only import using the selected release `91d4d2b432fa43c78ac21099f19c138d`. It built with zero warnings and errors, passed 14 unit tests and passed the PostgreSQL/HTTP integration scenario.

| Dealer action | Observed result |
| --- | --- |
| Choose a mixed CSV, preview, cancel and reopen | The original inventory of 26 was unchanged. |
| Switch the preview between Armenian, English and Russian | The same selected file and row results remained visible. |
| Submit the invalid file | HTTP 409, zero saved. |
| Select a corrected two-row file and confirm | HTTP 200, two saved, total 28. Each stored purchase matched the corrected CSV. |
| Repeat the same commit | HTTP 409. Inventory remained at 28 with the same stock identifiers. |

The installed release subsequently served the existing example vehicle with its original sale and balances. Its read-only mixed preview retained all 26 vehicles in that installation. See the [sanitized readback](autoledger-002-live.json) and [local reproduction steps](../README.md).
