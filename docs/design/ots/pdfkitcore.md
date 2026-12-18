## PdfKit.Core OTS Design

PdfKit.Core (`DemaConsulting.PdfKit.Core`) is the PDF reading and writing library used by
FileAssert.

### Purpose

PdfKit.Core is chosen to open the PDF documents under test for `pdf:` assertions and to create the
PDF files used by the `FileAssert_Pdf` self-validation test and the unit test fixtures. It is a
managed, MIT-licensed library from the same organization as FileAssert, targets the same .NET
runtimes, and has no native assets, so it works unchanged on every supported platform.

### Features Used

- Opening a PDF document from a stream, with an optional password
  (`PdfDocument.Open(Stream, string?)`); the library reads the stream into memory itself and does
  not need it to be seekable. The password may be the user password or the owner password, for each
  encryption scheme the library supports, and is ignored for a document that is not encrypted.
- The page count of an opened document (`PdfDocument.PageCount`), available without reading page
  content.
- The document information fields Title, Author, Subject, Keywords, Creator, and Producer
  (`PdfDocument.Info`).
- Opening a document that has only an owner password (an empty user password) without a password;
  its content and encrypted metadata read normally.
- The effective PDF version (`PdfDocument.Version`: the catalog version when later than the header), the
  document language (`PdfDocument.Language`), and whether the document is encrypted
  (`PdfDocument.IsEncrypted`, which stays true when it was opened with its password).
- The tagged claim from the structure tree (`PdfStructureTree.Read`, `IsTagged`).
- The XMP metadata (`PdfDocument.GetXmpInfo`) with its well-formedness, the PDF/A part and conformance
  level, and the PDF/UA part; null when the document has no metadata stream.
- The embedded files (`PdfDocument.EmbeddedFiles`), the outline (`PdfDocument.Outline`, with the total
  count at every level), and the interactive form (`PdfDocument.Form`, with its terminal fields), each
  with a truncation flag that is set when the library stopped reading at its limit.
- The repair status (`PdfDocument.IsRepaired`) and the issues found when the pages are validated
  (`PdfDocument.ValidatePages`), each with a severity and a message.
- The PDF/A-3 problem checker (`PdfAChecker.Check`) and the PDF/UA-1 problem checker
  (`PdfUaChecker.Check`), each returning a list of issues with a kind and a message; a PDF/UA issue also
  has a severity and the zero-based page it belongs to. They are checkers, not validators.
- Creating a document with pages, text, and document information (`PdfDocument.Create`,
  `AddPage`, the page content builder, the `Info` setters, and `ToArray`), used by the
  self-validation test and the test fixtures only. The fixtures also use the structure builder
  (`PdfDocument.StructureBuilder`) to write tagged documents and `PdfEncryptionOptions` to write
  encrypted documents, and the language setter, the PDF/A and PDF/UA identification, the embedded file
  and outline builders, invisible text, and the low-level object model to write documents with
  attachments, bookmarks, hidden text, form fields, and fonts without a text mapping.
- The `PdfException` family: `PdfFormatException` for input that is not a valid PDF,
  `PdfPasswordException` for a document that needs a user password and is opened without it or
  with a wrong one, and `PdfUnsupportedFeatureException`; `PdfException` is the single base type
  for every PDF-specific failure. The failure code of the exception (`PdfException.Code`;
  `PdfErrorCodes.EncryptionPasswordRequired` or `EncryptionPasswordIncorrect`) tells a missing
  password from an incorrect one, so FileAssert selects its message by the code and never reads or
  writes the exception text.

### Integration Pattern

PdfKit.Core is referenced as a NuGet package by the main `DemaConsulting.FileAssert` project. The
PDF types are confined to the `FileAssertPdfAssert` unit (open, metadata, page count, and error
classification), the `FileAssertPdfDocumentChecks` unit (the document-level checks), the `Validation`
unit (fixture creation), and `Program` (`PdfException` is an expected failure that is reported as a
plain error). The asserter opens the document under test, reads the page, metadata, and text
information, and applies the configured rules and checks. A parse failure is caught at the asserter
boundary and reported through the context; a failure raised later, while the assertions read the
document, is caught around the assertions and reported as a failure of that file, so the run
continues. PdfKit messages describe the file and never carry the password FileAssert passed to it.

PdfKit is pre-1.0 and its API can change in any pre-release. The package reference is therefore
pinned to an exact version, with a comment in the project file, and is bumped together with
PdfKit.Layout and PdfKit.Signing, which depend on the same version of PdfKit.Core.

### Licensing

The library is MIT licensed. The package also carries third-party font data (Adobe font metrics
files and the Adobe Glyph List) with their own notices, which the license conclusion in the
project file records for the SBOM.
