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
- Creating a document with pages, text, and document information (`PdfDocument.Create`,
  `AddPage`, the page content builder, the `Info` setters, and `ToArray`), used by the
  self-validation test and the test fixtures only. The fixtures also use the structure builder
  (`PdfDocument.StructureBuilder`) to write tagged documents and `PdfEncryptionOptions` to write
  encrypted documents.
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
classification), the `Validation` unit (fixture creation), and `Program` (`PdfException` is an
expected failure that is reported as a plain error). The asserter opens the document under test,
reads the page, metadata, and text information, and applies the configured rules. A parse failure
is caught at the asserter boundary and reported through the context; a failure raised later, while
the document information of a malformed PDF is read, reaches `Program`, which reports it as a plain
error.

PdfKit is pre-1.0 and its API can change in any pre-release. The package reference is therefore
pinned to an exact version, with a comment in the project file, and is bumped together with
PdfKit.Layout, which depends on the same version of PdfKit.Core.

### Licensing

The library is MIT licensed. The package also carries third-party font data (Adobe font metrics
files and the Adobe Glyph List) with their own notices, which the license conclusion in the
project file records for the SBOM.
