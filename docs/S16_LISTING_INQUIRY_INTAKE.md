# S16: Listing inquiry intake

Companion to `RealEstateMLS/docs/L8_L16_INQUIRY_HARDENING_DESIGN.md` (sections 0 to 2). The wire format is `docs/contracts/LEAD_INTAKE_CONTRACT.md`.

## What it does

A visitor who asks about a listing on the search site becomes a lead in the existing inquiry inbox. The search site saves the inquiry first, then posts it server to server to `POST /internal/leads/listing` on this site. There is no mail server, inbox or form on the search side.

## Decisions

| # | Decision |
|---|---|
| 1 | One dedicated secret, `Leads:IntakeToken` (at least 32 characters), sent as `X-Internal-Token` and compared in fixed time. Without it the endpoint answers 404, so the release is inert until the owner configures it. |
| 2 | A new lead type, Listing (`LeadKind.Listing`), with a form spec used for validation, labels and admin display only. It has no page: `LeadForms.PublicSpecs` excludes it, so `/thanks/listing` is a 404 and the public form tests do not cover it. |
| 3 | No migration. `Kind` is stored as before; the new value needs no schema change. |
| 4 | The office is notified (`LeadNotifyEmails`); no agent is assigned. The visitor acknowledgement follows the existing switch. Reply-to is the visitor. |
| 5 | Spam verdicts from the search side (`honeypot`, `fast`, `token`) are stored as Spam, skip validation and send no mail. The owner can use "Not spam" and "Send notification". |
| 6 | Retries are the sender's job. A repeat `submissionId` answers 200 with `duplicate: true` and stores nothing. A refused payload is 400 and the sender gives up. 503 means the lead tables are not ready. |
| 7 | The listing page link is kept only when it is https, has no user information and is on the search host (settings Search service address, else `Search:ApiBaseUrl`). Otherwise it is stored blank. Admin shows it as a link only under the same test. |

## Files

- `Common/LeadIntake.cs`: the endpoint.
- `Common/LeadForms.cs`: the Listing spec, `PublicSpecs`, `ExtraEntriesWithIds`.
- `Common/Email/LeadMail.cs`: subject `New listing inquiry from {name}: {address or MLS number}`.
- `Components/Admin/LeadDetail.razor`: the "Listing page" link.
- `Common/SiteEndpoints.cs`: `lead intake: configured|not configured` in `/internal/diag`.
- `scripts/make-server-settings.ps1`: checks `Leads:IntakeToken` is at least 32 characters when the file has a Leads section.

## Tests

`tests/BeautifulDay.Tests/LeadIntakeTests.cs`, against the shared fixture `Fixtures/lead-intake-v1.json`. A guard test fails if any tracked appsettings file holds a non-empty `Leads:IntakeToken`.
