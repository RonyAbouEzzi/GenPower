# Two ways to enter a meter reading

Open **Admin → Meter readings**. Both entry options are also available on the staff overview.

| | Enter manually | Read from photo |
|---|---|---|
| First input | Select the resident / metered subscription | Upload a meter photo and choose its billing month |
| How the meter is chosen | Staff selects the assigned connection | OCR matches the number against registered active metered connections |
| Previous kWh | Last confirmed value stored for that meter | Last confirmed value stored for the identified meter |
| New cumulative kWh | Staff types it | OCR suggests it; staff reviews or corrects it |
| Is a photo required? | No; optional evidence is supported | Yes |
| Resident-name search required? | A resident/meter selection is used | No |
| When the resident sees the update | After explicit confirmation | After explicit confirmation |

The previous value is authoritative database history, not a second OCR guess. For example, a saved previous value of 1000 and a new value of 1100 produce consumption of 100 kWh. The existing metered invoice formula then multiplies that consumption by the agreed price per kWh. Fixed subscriptions do not need meter readings.

## Photo entry

1. Choose **Read from photo**. Include one meter's unique number and its cumulative kWh display in a clear JPEG/PNG, up to 5 MB.
2. Azure OCR returns text lines, word confidence, and bounding polygons. The number following **NO.**, **NO:**, or a separate **NO** label identifies the meter. The application matches complete registered meter numbers, allowing case/spacing/separator variations. A numeric-only meter number must occur in a meter/serial label context, so a consumption value cannot identify a resident by itself.
3. One unambiguous match loads the assigned resident, exact meter number, generator, previous confirmed kWh, and suggested new value. There is no resident selector in this flow.
4. If no match is available, enter the exact number shown on the photo or upload another image. An unknown number cannot create a draft. When entered explicitly, the screen labels the match as **Exact meter number entered**.
5. Review the new reading, save the draft, then confirm the resident, meter number, kWh value, and billing month. Only confirmation advances the meter history and queues `MeterReadingPosted` for the resident app.

Serial numbers, voltage/current/frequency labels, and multiple competing values are not automatically treated as kWh. Ambiguous comma-separated values and low-confidence digits require entry by a person. OCR is assistance; a human remains responsible for comparing the display and identifying the meter correctly.

## Correctness and privacy

- A photo review carries an encrypted receipt valid for 20 minutes, tied to the uploading staff account. It binds the photo to the identified meter and subscription. Posted resident/subscription IDs cannot redirect the reading.
- The assignment and previous reading are checked from the database again. The new value cannot decrease. Duplicate meter/month records are rejected.
- Two registered meters or conflicting normalized identifiers do not automatically select a resident.
- A photo attached through manual entry is rejected if it positively identifies another meter or multiple registered meters.
- Temporary photos require the uploading account's valid receipt. Uploaded files are kept outside `wwwroot`. Saved reading photos remain behind the existing authenticated reading route.
- Confirmation writes the meter change and outgoing event together. The Client app displays that resident's previous/current readings and calculated consumption from its own database.

No database schema change or re-scaffolding is required for these entry screens.

## Verification

The .NET tests cover recognition/parsing, numeric serial versus display values, complete-number matching, normalization collisions, ambiguity, invalid/modified/cross-account receipts, changed assignments, and fixed-plan exclusion. A real-MySQL integration test uses an injected OCR response to identify a resident, save and confirm a photo reading, then save/confirm a manual reading without a photo. The Client handler persists 1000 → 1100 and 1100 → 1150 kWh respectively.

Twenty HTTP/form checks against both running apps and RabbitMQ verify the separate pages, upload with no resident selection, missing-key fallback, exact-number lookup, protected photo access, draft/confirmation, optional-photo manual entry, and delivery of previous/new values to the resident. The browser also verified both forms, live consumption previews, and narrow-screen layout. Screenshots `meter-photo-review.jpg` and `manual-reading-entry.jpg` use a clearly labeled synthetic test meter; the photo-screen capture demonstrates the exact-number fallback with OCR unavailable.

**Live Azure recognition verified on 9 November 2026:** all five supplied real photos were submitted to the configured Azure resource. The production enhancement pipeline matched six complete counters, including the two-meter photo. Original images, private OCR responses, identifying meter numbers, and API keys remain outside the public repository. Earlier screenshots and fallback checks above are historical evidence, not the new live-recognition results.

The adapter uses Azure's documented [Image Analysis Read response](https://learn.microsoft.com/en-us/rest/api/computervision/analyze/image?view=rest-computervision-v4.0%20%282024-02-01%29), retaining text lines and word confidence for meter identification.


## Month filtering and confirmed corrections

The readings list defaults to the current month in Beirut and accepts another billing month through its month filter. Drafts have an explicit Edit action. The latest confirmed reading can be corrected before invoicing, with its original previous value retained, a correction reason, explicit verification, and a version check. The resident receives the corrected snapshot through the existing message type. Invoiced readings and older confirmed readings followed by a later confirmation remain protected. See `MONTHLY-BILLING.md` for the full workflow and concurrency rules.


## Mechanical counters: whole-number convention

The red wheel represents tenths of a kWh. Round the result to the nearest whole kWh. A red digit of 0–4 keeps the black digits as shown, and a red digit of 5–9 adds 1 kWh. For example, **19991.4 becomes 19991 kWh** and **19991.5 becomes 19992 kWh**. Digital displays keep their explicit decimal readings. Reupload photos from a review opened before the rounding update to get the corrected suggestions.

The geometry-aware reader joins split counter words beside the kWh unit and pairs each counter with its nearby complete NO. serial label. It ignores electrical ratings and the 10000/1000/100/10/1/0.1 scale printed below the wheels. Clipped serial labels at an image edge do not identify a resident. Multiple assigned meters require explicit exact-number selection; the protected review receipt preserves a separate suggestion for each authorized meter.

When the red digit is missing or uncertain, the server uses focused, enlarged counter crops and a green-channel contrast pass. Crops are processed in memory and sent only to the configured Azure resource. Low-confidence digits are not accepted, and an unreadable digit requires manual correction instead of silently dropping it. Focused API failures, rate limits, or the eight-call enhancement budget leave manual entry available. A clear full-photo reading needs no additional OCR calls. Photos over 24 megapixels or with unsupported orientation require a smaller upright photo or manual entry.

SkiaSharp 4.155.0 provides image processing, with Linux native assets included for the container build. It is [MIT licensed](https://github.com/mono/SkiaSharp/blob/main/LICENSE.txt); no extra image-processing service account is needed. The original uploaded photo remains the private review evidence.

The latest verification is in `evidence/mechanical-ocr-http.json` and `evidence/mechanical-ocr-tests.json`. These checks cover actual MVC upload, meter lookup, database previous value, whole-number suggestion, private photo access, rejection of decreasing readings, draft-only saving, explicit confirmation, and RabbitMQ delivery to the resident. The update requires no database migration or reset.
