---
id: TASK-587
parent: null
feature: null
status: done
priority: P3
assignee: ai
created: 2026-10-13
depends-on: []
blocks: []
findings: [FIELD-032]
pr: null
github-issue: null
jira-key: null
---

# An HTML-only mail puts its inline image beside the HTML, where `cid:` has no defined resolution

## Context

Found while doing TASK-585 (its close-gate review). `SmtpEmailSender.BuildMailMessage`
(`Birko.Messaging/Email/SmtpEmailSender.cs`) now makes an inline attachment with a `ContentId` a `LinkedResource` of the
HTML view, but **only when `PlainTextBody` is also set**, because only then is there an HTML view. With an HTML body
alone, the image is still added to `mail.Attachments`, so the mail is `multipart/mixed{ text/html, image }`. RFC 2387
defines `cid:` resolution within `multipart/related`. Clients that resolve it in `mixed` do so by leniency, and others
show the image as an attachment and a broken image in the body. TASK-585 left this path unchanged on purpose: its
criterion 2 is "one body, unchanged".

## Acceptance criteria

- [x] An HTML-only mail with an inline `ContentId` attachment is `multipart/related{ text/html, image }` on the wire (one
      HTML `AlternateView` carrying the image as a `LinkedResource`, no `Body`), and a non-inline attachment still
      makes the whole `multipart/mixed`.
- [x] An HTML-only mail **without** inline images stays a single `text/html` part.
- [x] Asserted in `SmtpEmailSenderWireTests` (pickup-directory `.eml`), and the old construction turns it red.

## Out of scope

- The both-bodies case: done in TASK-585.

## Human test plan

N/A — the MIME structure is asserted on the wire; TASK-585's human test (a real client) covers rendering.

## Done (2026-12-07), signed off by the user

`SmtpEmailSender.BuildMailMessage`: HTML with no plain body and an inline `ContentId` attachment goes out as one HTML
`AlternateView` (no `Body`) carrying the image as a `LinkedResource`. On the wire (`SmtpEmailSenderWireTests`, three new
tests): alone, `multipart/related{ text/html, image/png }`; with a regular attachment,
`mixed{ alternative{ related{ text/html, image/png } }, application/pdf }`. System.Net.Mail wraps the views of a mail
with attachments in `alternative` even when there is one; `cid:` resolves inside the `related` part, which is what
matters. HTML-only without an inline image is unchanged (one `text/html` part; with a file, `mixed{ text/html, file }`).
Red on the old construction (measured: `mixed` instead of `related`, and the image beside the HTML).
Birko.Messaging.Tests 119/119, Birko.Messaging.Razor.Tests 39/39.

Added at the user's request after a Mailpit look (2026-12-07): an inline image keeps its file name. A `LinkedResource`
carries none, so a client listing inline images named it after its Content-ID (`logo`, no extension); it now sets
`ContentType.Name` from the attachment's file name, in both the HTML-only and the both-bodies (TASK-585) paths. Asserted
in the three inline wire tests (red without it, measured). In Mailpit (FlowerFur's local one), the HTML-only mails with an
inline image, with and without a PDF, render the image in the body, and the inline part is listed as `logo.png`. Mailpit
also rendered the old `mixed` construction, so it cannot show the original defect; the wire tests are the proof of the
structure.
