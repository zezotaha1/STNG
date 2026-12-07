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

The HTTP test submits synthetic PDF bytes to POST /api/files as multipart/form-data, with a file part named file, filename water.pdf, content type application/pdf and an authenticated parent bearer token. The uploader has STNG.Files.Upload in the test database. A second parent without that grant receives 403. A successful upload returns 200 and a Ready asset with the expected byte length and SHA-256. Pass its id as fileId to the family PDF import route. The test uses the host file pipeline, an isolated filesystem storage root, disposable SQL Server, the hosted extraction worker and a recording drafting provider. It verifies the reviewed selection becomes an unpublished draft. The physical Flutter picker, network transport on a device, production infrastructure and production AI remain separate checks.

Verified locally with two passing SQL Server HTTP tests, PdfDraftTests and LessonAuthoringApiTests. The two-page fixture produced "Rain fills rivers." and the Arabic phrase for cold water, with both page numbers preserved through the provider and review endpoint. A separate blank PDF produced MissingTextLayer, zero additional provider calls and no drafts. Attempting to accept that import returned HTTP 409.
