# PDF lesson drafting

An active family owner or admin can submit a ready PDF. A family member also needs the ImportPdf permission. The adult must pass File Management's read policy. An adult can designate an unreferenced upload they own as a family source. Existing family references must include the requested family. The first import pins the file to that family and prevents replacement or deletion through File Management.

| Method and route under /api/families/{familyId}/library/pdf-imports | Behavior |
| --- | --- |
| POST | Accept a file ID, request ID, and optional requested lesson count. Return HTTP 202 with the import ID. Repeating the request returns the same operation. |
| GET /{id} | Read the proposed sections and current review version. |
| PUT /{id}/sections | Replace the proposed split with a reviewed list of titles, contents and page ranges using the current version. |
| POST /{id}/accept | Explicitly select zero-based section indexes from the current version. Return the new draft lesson IDs. |

The request and ABP job share one SQL transaction. Before extracting text for the drafting provider, the worker reloads the initiating adult, checks current family and file access, and verifies the content hash and PDF header. Adult review rechecks authorization. Acceptance and draft creation share a transaction. Concurrent or stale edits cannot replace a completed review. Publishing follows the existing separate lesson publication workflow.

The worker extracts the embedded text locally with PdfPig and supplies the drafting provider with numbered pages. SQL retains the pinned source reference, proposals and review history. The extractor uses the PDF's embedded Unicode mapping. The fixture contains English on one page and a horizontal Arabic phrase on another. For simple Arabic lines the extractor orders positioned glyphs from right to left and normalizes contextual forms. Complex layouts, erroneous font mappings and mixed-direction pages need separate validation. An incorrect embedded Unicode mapping can change a letter even when the PDF renders correctly.

Poll the existing import status until sections are available or extractionFailure is present. MissingTextLayer covers blank and image-only pages, including a blank page inside a multi-page file. EncryptedPdf, UnsupportedTextLayout, InvalidPdf and ExtractionLimit also end extraction. No proposals or drafts are created for a rejected extraction. Submit a readable replacement as a new import. OCR is outside this path. Library:PdfExtraction settings MaximumPages (500) and MaximumCharacters (1000000) are configurable worker safeguards.

The HTTP test starts from a synthetic ready file in File Management storage and uses the hosted worker, a recording provider and isolated SQL Server. It checks extracted page content through adult review and acceptance. Production AI provider selection and the client upload journey remain separate.

Verified locally with two passing SQL Server HTTP tests, PdfDraftTests and LessonAuthoringApiTests. The two-page fixture produced "Rain fills rivers." and the Arabic phrase for cold water, with both page numbers preserved through the provider and review endpoint. A separate blank PDF produced MissingTextLayer, zero additional provider calls and no drafts. Attempting to accept that import returned HTTP 409.
