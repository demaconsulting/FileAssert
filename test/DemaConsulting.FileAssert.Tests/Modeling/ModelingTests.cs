// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.IO.Compression;

using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;

using DemaConsulting.FileAssert.Utilities;

using DemaConsulting.PdfKit;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Subsystem tests for the Modeling subsystem.
/// </summary>
[Collection("Sequential")]
public class ModelingTests
{
    /// <summary>
    ///     Verifies that the Modeling subsystem executes the full test → file → rule
    ///     chain without errors when all constraints are satisfied.
    /// </summary>
    [Fact]
    public void Modeling_ExecuteChain_PassesWhenAllConstraintsMet()
    {
        // Arrange - create a real file with content that satisfies all rules
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "Copyright (c) DEMA Consulting");

        var testData = new FileAssertTestData
        {
            Name = "License Check",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.txt",
                    Min = 1,
                    Text =
                    [
                        new FileAssertRuleData { Contains = "Copyright" }
                    ]
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - no errors reported
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports failures through the context
    ///     when a content rule is not satisfied.
    /// </summary>
    [Fact]
    public void Modeling_ExecuteChain_ReportsFailuresThroughContext()
    {
        // Arrange - create a file that does NOT contain the required text
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license header here");

        var testData = new FileAssertTestData
        {
            Name = "License Check",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.txt",
                    Text =
                    [
                        new FileAssertRuleData { Contains = "Copyright" }
                    ]
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - an error was reported and the exit code is non-zero
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports a pattern that matches no file, and declares
    ///     no count constraint, as an error that names the pattern and the test.
    /// </summary>
    [Fact]
    public void Modeling_NoMatchingFiles_PatternMatchesNothing_ReportsError()
    {
        // Arrange - an empty directory and a pattern with no min, max, or count
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs Present",
            Files = [new FileAssertFileData { Pattern = "docs/*.md" }]
        });

        // Act - the context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            test.Run(context, tempDir.DirectoryPath);
            exitCode = context.ExitCode;
        }

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: pattern 'docs/*.md' in test 'Docs Present' matched no files",
            File.ReadAllText(logPath));
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports an xml, html, json, or yaml query that declares no
    ///     count, min, or max and matches nothing as an error that names the query, and accepts the same
    ///     query when it states the emptiness with <c>count: 0</c>.
    /// </summary>
    [Fact]
    public void Modeling_NoMatchingQueries_AllKinds_ReportError()
    {
        // Arrange - one document per query kind, and a query that matches nothing in each
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("data.xml"), "<root><item/></root>");
        File.WriteAllText(tempDir.GetFilePath("data.html"), "<html><body><p>x</p></body></html>");
        File.WriteAllText(tempDir.GetFilePath("data.json"), "{\"items\":[1]}");
        File.WriteAllText(tempDir.GetFilePath("data.yaml"), "items:\n  - a\n");

        static FileAssertTest CreateTest(int? count) => FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Queries",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "data.xml",
                    Count = 1,
                    Xml = [new FileAssertQueryData { Query = "//missing-xml", Count = count }]
                },
                new FileAssertFileData
                {
                    Pattern = "data.html",
                    Count = 1,
                    Html = [new FileAssertQueryData { Query = "//missing-html", Count = count }]
                },
                new FileAssertFileData
                {
                    Pattern = "data.json",
                    Count = 1,
                    Json = [new FileAssertQueryData { Query = "missing-json", Count = count }]
                },
                new FileAssertFileData
                {
                    Pattern = "data.yaml",
                    Count = 1,
                    Yaml = [new FileAssertQueryData { Query = "missing-yaml", Count = count }]
                }
            ]
        });

        var logPath = tempDir.GetFilePath("errors.log");

        // Act - run the unconstrained queries, then the same queries with count 0
        int unconstrainedExit;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            CreateTest(null).Run(context, tempDir.DirectoryPath);
            unconstrainedExit = context.ExitCode;
        }

        int zeroExit;
        using (var context = Context.Create(["--silent"]))
        {
            CreateTest(0).Run(context, tempDir.DirectoryPath);
            zeroExit = context.ExitCode;
        }

        // Assert - each unconstrained query is reported by name; the count: 0 queries pass
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, unconstrainedExit);
        foreach (var query in new[] { "//missing-xml", "//missing-html", "missing-json", "missing-yaml" })
        {
            Assert.Contains($"query '{query}' matched nothing", log);
        }

        Assert.Equal(0, zeroExit);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem rejects, when the test is created, every section that would
    ///     check nothing: a pdf block with no check, a pdf pages block with no bound, an empty list of
    ///     rules or queries, and an empty rule value.
    /// </summary>
    [Fact]
    public void Modeling_NoCheckSections_AreRejected()
    {
        // Arrange - one file entry per kind of section that checks nothing
        var entries = new (FileAssertFileData File, string Message)[]
        {
            (new FileAssertFileData { Pattern = "a.pdf", Pdf = new FileAssertPdfData { Password = "pw" } },
                "PDF assertion must specify at least one check"),
            (new FileAssertFileData
                {
                    Pattern = "a.pdf",
                    Pdf = new FileAssertPdfData { Pages = new FileAssertPdfPagesData() }
                },
                "PDF 'pages' must specify at least one of 'min' or 'max'"),
            (new FileAssertFileData { Pattern = "a.txt", Text = [] },
                "Text assertion must specify at least one rule"),
            (new FileAssertFileData { Pattern = "a.xml", Xml = [] },
                "XML assertion must specify at least one query"),
            (new FileAssertFileData { Pattern = "a.html", Html = [] },
                "HTML assertion must specify at least one query"),
            (new FileAssertFileData { Pattern = "a.json", Json = [] },
                "JSON assertion must specify at least one query"),
            (new FileAssertFileData { Pattern = "a.yaml", Yaml = [] },
                "YAML assertion must specify at least one query"),
            (new FileAssertFileData { Pattern = "a.txt", Text = [new FileAssertRuleData { Contains = string.Empty }] },
                "Rule 'contains' must not be empty")
        };

        // Act & Assert - creating the test fails for each entry, with the message that names the problem
        foreach (var (file, message) in entries)
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                FileAssertTest.Create(new FileAssertTestData { Name = "Empty", Files = [file] }));
            Assert.Contains(message, exception.Message);
        }
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports a pattern inside a zip block that matches no
    ///     entry, and declares no count constraint, as an error that names the test and the archive.
    /// </summary>
    [Fact]
    public void Modeling_NoMatchingFiles_ZipEntryPatternMatchesNothing_ReportsError()
    {
        // Arrange - an archive without the requested entry
        using var tempDir = new TemporaryDirectory();
        using (var zip = ZipFile.Open(tempDir.GetFilePath("archive.zip"), ZipArchiveMode.Create))
        {
            zip.CreateEntry("readme.txt");
        }

        var logPath = tempDir.GetFilePath("errors.log");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Package",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.zip",
                    Count = 1,
                    Zip = new FileAssertZipData
                    {
                        Files = [new FileAssertFileData { Pattern = "license.txt" }]
                    }
                }
            ]
        });

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            test.Run(context, tempDir.DirectoryPath);
            exitCode = context.ExitCode;
        }

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: pattern 'license.txt' in test 'Package' matched no files in '", log);
        Assert.Contains("archive.zip", log);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem rejects a text rule that specifies more than one rule key,
    ///     wherever the rule is declared: in <c>text</c>, in <c>pdf.text</c>, and in a zip entry.
    /// </summary>
    [Fact]
    public void Modeling_MultiKeyRule_TextAndPdfText_ThrowsInvalidOperationException()
    {
        // Arrange - the same two-key rule in each of the three places a text rule can be declared
        var twoKeys = new FileAssertRuleData { Contains = "hello", Matches = "qqq" };
        var inText = new FileAssertFileData { Pattern = "a.txt", Count = 1, Text = [twoKeys] };
        var inPdfText = new FileAssertFileData
        {
            Pattern = "a.pdf",
            Count = 1,
            Pdf = new FileAssertPdfData { Text = [twoKeys] }
        };
        var inZip = new FileAssertFileData
        {
            Pattern = "a.zip",
            Count = 1,
            Zip = new FileAssertZipData { Files = [inText] }
        };

        // Act & Assert - creating the test fails for each, naming both keys
        foreach (var file in new[] { inText, inPdfText, inZip })
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                FileAssertTest.Create(new FileAssertTestData { Name = "Rules", Files = [file] }));
            Assert.Contains("Rule must specify only one key, but specifies 'contains' and 'matches'", exception.Message);
        }
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports a parse error when a file-type
    ///     assertion block is declared but the file cannot be parsed as the declared format.
    /// </summary>
    [Fact]
    public void Modeling_FileTypeParsing_InvalidXml_ReportsParseError()
    {
        // Arrange - create a file with invalid XML content
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("config.xml"), "this is not valid xml <<>>");

        var testData = new FileAssertTestData
        {
            Name = "XmlCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.xml",
                    Xml =
                    [
                        new FileAssertQueryData { Query = "//root", Count = 1 }
                    ]
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - an error was reported because the file could not be parsed as XML
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that the Modeling subsystem evaluates XPath query assertions against
    ///     a valid XML document and reports no error when the count constraint is satisfied.
    /// </summary>
    [Fact]
    public void Modeling_QueryAssertions_XmlQueryMeetsCount_NoError()
    {
        // Arrange - create a valid XML file with elements the query will match
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("config.xml"), """
            <configuration>
              <setting key="env">production</setting>
              <setting key="debug">false</setting>
            </configuration>
            """);

        var testData = new FileAssertTestData
        {
            Name = "XmlQueryCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.xml",
                    Xml =
                    [
                        new FileAssertQueryData { Query = "//configuration/setting", Min = 1 }
                    ]
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - no errors reported because the query matched the expected count
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that the Modeling subsystem applies a text content assertion to a zip archive
    ///     entry and reports no error when the constraint is satisfied.
    /// </summary>
    [Fact]
    public void Modeling_ZipEntryContentAssertions_TextContentPassesWhenConstraintsMet()
    {
        // Arrange - create a zip file containing a text entry with known content
        using var tempDir = new TemporaryDirectory();
        var zipPath = tempDir.GetFilePath("archive.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("entry.txt");
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            writer.Write("hello world");
        }

        var testData = new FileAssertTestData
        {
            Name = "ZipTextContentCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.zip",
                    Zip = new FileAssertZipData
                    {
                        Files =
                        [
                            new FileAssertFileData
                            {
                                Pattern = "entry.txt",
                                Text =
                                [
                                    new FileAssertRuleData { Contains = "hello world" }
                                ]
                            }
                        ]
                    }
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - no errors reported; the text constraint was satisfied by the zip entry content
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports a failure with breadcrumb-style error
    ///     messages when a text assertion on a zip entry does not pass.
    /// </summary>
    [Fact]
    public void Modeling_ZipEntryContentAssertions_FailureReportsWithBreadcrumbs()
    {
        // Arrange - create a zip file containing a text entry; the assertion will fail
        using var tempDir = new TemporaryDirectory();
        var zipPath = tempDir.GetFilePath("archive.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("entry.txt");
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            writer.Write("hello world");
        }

        var testData = new FileAssertTestData
        {
            Name = "ZipBreadcrumbCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.zip",
                    Zip = new FileAssertZipData
                    {
                        Files =
                        [
                            new FileAssertFileData
                            {
                                Pattern = "entry.txt",
                                Text =
                                [
                                    new FileAssertRuleData { Contains = "not-present" }
                                ]
                            }
                        ]
                    }
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        var logPath = tempDir.GetFilePath("errors.log");

        // Act - run inside an explicit scope so the context (and its log writer) is disposed
        // before the log file is read; the exit code is captured before disposal
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            test.Run(context, tempDir.DirectoryPath);
            exitCode = context.ExitCode;
        }

        // Assert - an error was reported, exit code is non-zero, and the log message carries
        // both the zip filename and the entry name as breadcrumbs
        Assert.NotEqual(0, exitCode);
        var logContents = File.ReadAllText(logPath);
        Assert.Contains("archive.zip", logContents);
        Assert.Contains("entry.txt", logContents);

    }

    /// <summary>
    ///     Verifies that the Modeling subsystem parses a matched file as a PDF document (a file-type
    ///     parse distinct from a query assertion) and applies a page-count constraint successfully.
    /// </summary>
    [Fact]
    public void Modeling_FileTypeParsing_ValidPdf_ParsesAndAppliesPageCount_NoError()
    {
        // Arrange - generate a single-page PDF so the pdf: block exercises real PDF parsing
        using var tempDir = new TemporaryDirectory();
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.A4)
                .BeginContent()
                    .BeginText()
                    .SetFont(PdfStandardFont.Helvetica, 12)
                    .MoveText(50, 700)
                    .ShowText("Report Body")
                    .EndText()
                    .Finish();
            File.WriteAllBytes(tempDir.GetFilePath("report.pdf"), document.ToArray());
        }

        var testData = new FileAssertTestData
        {
            Name = "PdfParseCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Pdf = new FileAssertPdfData
                    {
                        Pages = new FileAssertPdfPagesData { Min = 1, Max = 1 }
                    }
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the file parsed as a PDF and satisfied the page-count constraint
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem applies the document-level checks of a <c>pdf:</c> block to a
    ///     matched file through the file assertion.
    /// </summary>
    [Fact]
    public void Modeling_PdfDocumentChecks_FileAssertFile_AppliesChecks_NoError()
    {
        // Arrange - a PDF/A-3B document with a language and a bookmark
        using var tempDir = new TemporaryDirectory();
        using (var document = PdfDocument.Create())
        {
            document.Language = "en-US";
            var page = document.AddPage(PdfPageSize.A4);
            document.OutlineBuilder.Add("One", PdfDestinationTarget.Fit(page));
            document.EnablePdfA(PdfAConformance.A3b);
            File.WriteAllBytes(tempDir.GetFilePath("report.pdf"), document.ToArray());
        }

        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "PdfDocumentChecks",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Min = 1,
                    Pdf = new FileAssertPdfData
                    {
                        Version = new FileAssertPdfVersionData { Min = "1.4", Max = "2.0" },
                        Tagged = false,
                        Encrypted = false,
                        Conformance = new FileAssertPdfConformanceData { Pdfa = "3b" },
                        Bookmarks = new FileAssertPdfCountData { Min = 1 },
                        WellFormed = true,
                        Metadata = [new FileAssertPdfMetadataRuleData { Field = "Language", Matches = "^en" }]
                    }
                }
            ]
        });
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem applies the PDF/A and PDF/UA problem checks of a <c>pdf:</c>
    ///     block to a matched file through the file assertion.
    /// </summary>
    [Fact]
    public void Modeling_PdfConformanceChecks_FileAssertFile_AppliesChecks_NoError()
    {
        // Arrange - a blank PDF/A-3B document: clean for PDF/A, with PDF/UA problems
        using var tempDir = new TemporaryDirectory();
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.A4);
            document.EnablePdfA(PdfAConformance.A3b);
            File.WriteAllBytes(tempDir.GetFilePath("report.pdf"), document.ToArray());
        }

        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "PdfConformanceChecks",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Min = 1,
                    Pdf = new FileAssertPdfData { PdfaClean = true, PdfuaClean = false }
                }
            ]
        });
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports a PDF that fails its checks for that file only and
    ///     keeps checking the files after it.
    /// </summary>
    [Fact]
    public void Modeling_PdfCheckFailure_FailsOnlyThatFile_OtherFilesChecked()
    {
        // Arrange - two files whose attachment check fails around one that passes
        using var tempDir = new TemporaryDirectory();
        foreach (var (name, attachments) in new[] { ("a-first.pdf", 0), ("b-middle.pdf", 1), ("c-last.pdf", 0) })
        {
            using var document = PdfDocument.Create();
            document.AddPage(PdfPageSize.A4);
            if (attachments > 0)
            {
                document.EmbeddedFileBuilder.Add("data.txt", "data"u8.ToArray(), PdfEmbeddedFileOptions.Default);
            }

            File.WriteAllBytes(tempDir.GetFilePath(name), document.ToArray());
        }

        var logPath = tempDir.GetFilePath("errors.log");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "PdfFailureIsolation",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Min = 3,
                    Pdf = new FileAssertPdfData { Attachments = new FileAssertPdfCountData { Min = 1 } }
                }
            ]
        });

        // Act - the context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            test.Run(context, tempDir.DirectoryPath);
            exitCode = context.ExitCode;
        }

        // Assert - both failing files are named (the run went on after the first), the passing file is not
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("a-first.pdf", log);
        Assert.Contains("c-last.pdf", log);
        Assert.DoesNotContain("b-middle.pdf", log);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem applies the signature checks of a <c>pdf:</c> block to a matched
    ///     signed file through the file assertion.
    /// </summary>
    [Fact]
    public void Modeling_PdfSignatureChecks_FileAssertFile_AppliesChecks_NoError()
    {
        // Arrange - a signed PDF
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("signed.pdf"), FileAssertPdfSignatureChecksTests.BuildSignedPdf());
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "PdfSignatureChecks",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Min = 1,
                    Pdf = new FileAssertPdfData
                    {
                        Signatures = new FileAssertPdfSignaturesData
                        {
                            Count = new FileAssertPdfCountData { Min = 1, Max = 1 },
                            Valid = true,
                            CoversWholeFile = true
                        }
                    }
                }
            ]
        });
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports a PDF whose signature is not valid for that file only
    ///     and keeps checking the files after it.
    /// </summary>
    [Fact]
    public void Modeling_PdfSignatureChecks_TamperedSignature_FailsOnlyThatFile_OtherFilesChecked()
    {
        // Arrange - two tampered files around one intact file
        using var tempDir = new TemporaryDirectory();
        var signed = FileAssertPdfSignatureChecksTests.BuildSignedPdf();
        File.WriteAllBytes(tempDir.GetFilePath("a-first.pdf"), FileAssertPdfSignatureChecksTests.Tamper(signed));
        File.WriteAllBytes(tempDir.GetFilePath("b-middle.pdf"), signed);
        File.WriteAllBytes(tempDir.GetFilePath("c-last.pdf"), FileAssertPdfSignatureChecksTests.Tamper(signed));
        var logPath = tempDir.GetFilePath("errors.log");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "PdfSignatureIsolation",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Min = 3,
                    Pdf = new FileAssertPdfData { Signatures = new FileAssertPdfSignaturesData { Valid = true } }
                }
            ]
        });

        // Act - the context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            test.Run(context, tempDir.DirectoryPath);
            exitCode = context.ExitCode;
        }

        // Assert - both tampered files are named (the run went on after the first), the intact file is not
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("a-first.pdf", log);
        Assert.Contains("c-last.pdf", log);
        Assert.DoesNotContain("b-middle.pdf", log);
    }

    /// <summary>
    ///     Builds an AES-256 encrypted one-page PDF with a title and body text.
    /// </summary>
    /// <param name="userPassword">The user password of the document.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildProtectedPdfBytes(string userPassword)
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Protected Title";
        document.AddPage(PdfPageSize.A4)
            .BeginContent()
            .BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .MoveText(50, 700)
            .ShowText("Protected body text")
            .EndText()
            .Finish();
        return document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256(userPassword) });
    }

    /// <summary>
    ///     Creates the PDF assertions used by the password tests: they pass only when the document was opened.
    /// </summary>
    /// <param name="password">The password setting.</param>
    /// <returns>The PDF assertion data.</returns>
    private static FileAssertPdfData ProtectedPdfAssertions(string password)
    {
        return new FileAssertPdfData
        {
            Password = password,
            Metadata = [new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "Protected Title" }],
            Text = [new FileAssertRuleData { Contains = "Protected body text" }]
        };
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem opens a password-protected PDF with a password taken from an
    ///     environment variable and applies the metadata and text assertions to it.
    /// </summary>
    [Fact]
    public void Modeling_PasswordProtectedPdf_PasswordFromEnvironment_OpensAndAsserts_NoError()
    {
        // Arrange - an encrypted PDF and its password in a unique environment variable
        const string variable = "FILEASSERT_TEST_MODELING_PDF_PASSWORD";
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("secure.pdf"), BuildProtectedPdfBytes("modeling-secret-1"));
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "PdfPasswordCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Min = 1,
                    Pdf = ProtectedPdfAssertions("${" + variable + "}")
                }
            ]
        });
        using var context = Context.Create(["--silent"]);
        Environment.SetEnvironmentVariable(variable, "modeling-secret-1");

        try
        {
            // Act
            test.Run(context, tempDir.DirectoryPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem opens a password-protected PDF inside a zip archive.
    /// </summary>
    [Fact]
    public void Modeling_PasswordProtectedPdf_ZipEntry_OpensAndAsserts_NoError()
    {
        // Arrange - a zip archive holding an encrypted PDF
        const string variable = "FILEASSERT_TEST_MODELING_ZIP_PDF_PASSWORD";
        using var tempDir = new TemporaryDirectory();
        using (var zip = ZipFile.Open(tempDir.GetFilePath("package.zip"), ZipArchiveMode.Create))
        {
            using var stream = zip.CreateEntry("docs/secure.pdf").Open();
            stream.Write(BuildProtectedPdfBytes("modeling-secret-2"));
        }

        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "ZipPdfPasswordCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.zip",
                    Zip = new FileAssertZipData
                    {
                        Files =
                        [
                            new FileAssertFileData
                            {
                                Pattern = "docs/*.pdf",
                                Min = 1,
                                Pdf = ProtectedPdfAssertions("${" + variable + "}")
                            }
                        ]
                    }
                }
            ]
        });
        using var context = Context.Create(["--silent"]);
        Environment.SetEnvironmentVariable(variable, "modeling-secret-2");

        try
        {
            // Act
            test.Run(context, tempDir.DirectoryPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports a wrong password as a failure whose message does not
    ///     contain the password.
    /// </summary>
    [Fact]
    public void Modeling_PasswordProtectedPdf_WrongPassword_ReportsFailureWithoutPassword()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("secure.pdf"), BuildProtectedPdfBytes("modeling-secret-3"));
        var logPath = tempDir.GetFilePath("errors.log");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "PdfWrongPasswordCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.pdf",
                    Min = 1,
                    Pdf = ProtectedPdfAssertions("modeling-wrong-secret-3")
                }
            ]
        });

        // Act - the context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            test.Run(context, tempDir.DirectoryPath);
            exitCode = context.ExitCode;
        }

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("password is incorrect", log);
        Assert.DoesNotContain("modeling-wrong-secret-3", log);
        Assert.DoesNotContain("modeling-secret-3", log);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem parses an HTML document and evaluates an XPath node
    ///     count query, reporting no error when the count constraint is satisfied.
    /// </summary>
    [Fact]
    public void Modeling_QueryAssertions_HtmlQueryMeetsCount_NoError()
    {
        // Arrange - a valid HTML file with two paragraph elements
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("report.html"), """
            <!DOCTYPE html>
            <html>
            <head><title>Report</title></head>
            <body><p>one</p><p>two</p></body>
            </html>
            """);

        var testData = new FileAssertTestData
        {
            Name = "HtmlQueryCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.html",
                    Html = [new FileAssertQueryData { Query = "//p", Count = 2 }]
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem parses a YAML document and evaluates a dot-notation
    ///     query, reporting no error when the count constraint is satisfied.
    /// </summary>
    [Fact]
    public void Modeling_QueryAssertions_YamlQueryMeetsCount_NoError()
    {
        // Arrange - a valid YAML file with a server mapping
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("config.yaml"), """
            server:
              host: localhost
              port: 8080
            """);

        var testData = new FileAssertTestData
        {
            Name = "YamlQueryCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.yaml",
                    Yaml = [new FileAssertQueryData { Query = "server.host", Count = 1 }]
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem parses a JSON document and evaluates a dot-notation
    ///     query, reporting no error when the count constraint is satisfied.
    /// </summary>
    [Fact]
    public void Modeling_QueryAssertions_JsonQueryMeetsCount_NoError()
    {
        // Arrange - a valid JSON file with a server object
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("config.json"), """
            {
              "server": {
                "host": "localhost",
                "port": 8080
              }
            }
            """);

        var testData = new FileAssertTestData
        {
            Name = "JsonQueryCheck",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "*.json",
                    Json = [new FileAssertQueryData { Query = "server.host", Count = 1 }]
                }
            ]
        };

        var test = FileAssertTest.Create(testData);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem reports one failure header for a failing test, before its first
    ///     error, with the description when it has one and without it otherwise, and none for a passing test.
    /// </summary>
    [Fact]
    public void Modeling_FailingTest_ReportsHeaderOnce_WithOrWithoutDescription()
    {
        // Arrange - a described failing test, a failing test without a description, and a described passing test
        using var tempDir = new TemporaryDirectory();
        var failing = new FileAssertFileData { Pattern = "a-*.none" };
        var described = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Described",
            Description = "Why this test exists",
            Files = [failing, new FileAssertFileData { Pattern = "b-*.none" }]
        });
        var plain = FileAssertTest.Create(new FileAssertTestData { Name = "Plain", Files = [failing] });
        var passing = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Passing",
            Description = "Passes without checking files",
            Files = [new FileAssertFileData { Pattern = "*.none", Count = 0 }]
        });
        using var context = Context.Create(["--silent"]);

        // Act
        described.Run(context, tempDir.DirectoryPath);
        plain.Run(context, tempDir.DirectoryPath);
        passing.Run(context, tempDir.DirectoryPath);

        // Assert - headers are not errors: 3 errors, 5 messages, each header before its test's first error
        Assert.Equal(3, context.ErrorCount);
        Assert.Equal(5, context.ErrorMessages.Count);
        Assert.Equal("Test 'Described' failed - description: Why this test exists", context.ErrorMessages[0]);
        Assert.Equal("Test 'Plain' failed", context.ErrorMessages[3]);
        Assert.DoesNotContain(context.ErrorMessages, m => m.Contains("Passing", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that the Modeling subsystem echoes the text of the configuration (a description, a name, a pattern)
    ///     escaped, so that the failure header and the error line of a failing test are each one line without a raw
    ///     control or bidirectional character.
    /// </summary>
    [Fact]
    public void Modeling_FailingTest_ConfigurationTextWithControlCharacters_IsEscapedInEveryMessage()
    {
        // Arrange - a failing test whose name, description, and pattern hold control and bidirectional characters
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Do\u202Ecs",
            Description = "Red \u001B[31mtext\u001B[0m\nsecond line",
            Files = [new FileAssertFileData { Pattern = "a\u001B-*.none" }]
        });
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header and the error line are escaped text
        Assert.Equal(2, context.ErrorMessages.Count);
        Assert.Equal(
            "Test 'Do\\u202Ecs' failed - description: Red \\u001B[31mtext\\u001B[0m second line",
            context.ErrorMessages[0]);
        Assert.Equal(
            "Error: pattern 'a\\u001B-*.none' in test 'Do\\u202Ecs' matched no files",
            context.ErrorMessages[1]);
        Assert.All(context.ErrorMessages, message => Assert.DoesNotContain(message, character => char.IsControl(character)));
    }

    /// <summary>
    ///     Verifies that a damaged entry in an archive fails only that file: its failure is reported with the
    ///     reason, and the other file assertions of the test are still checked afterwards.
    /// </summary>
    [Fact]
    public void Modeling_FileFailure_CorruptZipEntry_FailsThatFileOnly_OthersStillChecked()
    {
        // Arrange - an archive whose only entry has a damaged local header, and a healthy file checked after it
        using var tempDir = new TemporaryDirectory();
        using (var zip = ZipFile.Open(tempDir.GetFilePath("a-archive.zip"), ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("inner.txt");
            using var stream = entry.Open();
            stream.Write("good"u8);
        }

        var archiveBytes = File.ReadAllBytes(tempDir.GetFilePath("a-archive.zip"));
        archiveBytes[0] = 0x00;
        File.WriteAllBytes(tempDir.GetFilePath("a-archive.zip"), archiveBytes);
        File.WriteAllText(tempDir.GetFilePath("b-plain.txt"), "hello");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Mixed",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "a-archive.zip",
                    Zip = new FileAssertZipData
                    {
                        Files =
                        [
                            new FileAssertFileData
                            {
                                Pattern = "inner.txt",
                                Text = [new FileAssertRuleData { Contains = "good" }]
                            }
                        ]
                    }
                },
                new FileAssertFileData
                {
                    Pattern = "b-plain.txt",
                    Text = [new FileAssertRuleData { Contains = "absent-text" }]
                }
            ]
        });
        using var context = Context.Create(["--silent"]);

        // Act - nothing may be thrown to the caller
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header introduces the failures, the damaged entry failed with a reason, and the later file
        // was still checked
        Assert.Equal(3, context.ErrorMessages.Count);
        Assert.Equal("Test 'Mixed' failed", context.ErrorMessages[0]);
        Assert.Contains("a-archive.zip > inner.txt' could not be read as text: ", context.ErrorMessages[1], StringComparison.Ordinal);
        Assert.Contains("b-plain.txt' does not contain expected text 'absent-text'", context.ErrorMessages[2], StringComparison.Ordinal);
        Assert.All(
            context.ErrorMessages,
            message => Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that hostile and malformed content in each parsed format (an entity-expansion bomb, a query that
    ///     selects no elements, a YAML document nested far too deeply, JSON with an escaped lone surrogate, and
    ///     HTML queried with a non-node expression) fails its own file with a clear message and nothing else.
    /// </summary>
    [Fact]
    public void Modeling_HostileContent_DeepAndMalformedInputs_FailCleanly()
    {
        // Arrange - one file per hazard
        using var tempDir = new TemporaryDirectory();
        var entities = string.Concat(Enumerable.Range(1, 9).Select(i =>
            $"<!ENTITY e{i} \"{string.Concat(Enumerable.Repeat($"&e{i - 1};", 10))}\">"));
        File.WriteAllText(
            tempDir.GetFilePath("a-bomb.xml"),
            $"<?xml version=\"1.0\"?><!DOCTYPE root [<!ENTITY e0 \"ha\">{entities}]><root>&e9;</root>");
        File.WriteAllText(tempDir.GetFilePath("b-count.xml"), "<root><a/></root>");
        File.WriteAllText(tempDir.GetFilePath("c-deep.yaml"), new string('[', 100_000));
        File.WriteAllText(tempDir.GetFilePath("d-surrogate.json"), "{\"\\ud83d\":1}");
        File.WriteAllText(tempDir.GetFilePath("e-page.html"), "<html><body><p>x</p></body></html>");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Hostile",
            Files =
            [
                new FileAssertFileData { Pattern = "a-bomb.xml", Xml = [new FileAssertQueryData { Query = "//root" }] },
                new FileAssertFileData { Pattern = "b-count.xml", Xml = [new FileAssertQueryData { Query = "count(//a)" }] },
                new FileAssertFileData { Pattern = "c-deep.yaml", Yaml = [new FileAssertQueryData { Query = "name" }] },
                new FileAssertFileData { Pattern = "d-surrogate.json", Json = [new FileAssertQueryData { Query = "name" }] },
                new FileAssertFileData { Pattern = "e-page.html", Html = [new FileAssertQueryData { Query = "count(//p)" }] }
            ]
        });
        using var context = Context.Create(["--silent"]);

        // Act - nothing may be thrown to the caller
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header, then exactly one failure per file, in order, and none is an unexpected failure
        Assert.Equal(6, context.ErrorMessages.Count);
        Assert.Equal("Test 'Hostile' failed", context.ErrorMessages[0]);
        Assert.Contains("a-bomb.xml' could not be parsed as an XML document", context.ErrorMessages[1], StringComparison.Ordinal);
        Assert.Contains("query 'count(//a)' must select elements", context.ErrorMessages[2], StringComparison.Ordinal);
        Assert.Contains("c-deep.yaml' could not be parsed as a YAML document", context.ErrorMessages[3], StringComparison.Ordinal);
        Assert.Contains("d-surrogate.json' query 'name' could not be evaluated", context.ErrorMessages[4], StringComparison.Ordinal);
        Assert.Contains("is not a valid XPath expression that selects nodes", context.ErrorMessages[5], StringComparison.Ordinal);
        Assert.All(
            context.ErrorMessages,
            message => Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that the YAML content rules of the Modeling subsystem hold through the whole file pipeline: tags
    ///     are data, <c>yes</c> is a string, only the first document is queried, and a repeated key fails its own
    ///     file with its position.
    /// </summary>
    [Fact]
    public void Modeling_YamlContentSemantics_TagsDocumentsAndDuplicateKeys_BehaveAsDocumented()
    {
        // Arrange - one file per rule
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a-tags.yaml"), "a: !!str 5\nb: !custom 6\n");
        File.WriteAllText(tempDir.GetFilePath("b-dup.yaml"), "a: 1\na: 2\n");
        File.WriteAllText(tempDir.GetFilePath("c-docs.yaml"), "a: 1\n---\nb: 2\n");
        File.WriteAllText(tempDir.GetFilePath("d-yes.yaml"), "flag: yes\n");
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "YamlContent",
            Files =
            [
                new FileAssertFileData
                {
                    Pattern = "a-tags.yaml",
                    Yaml = [new FileAssertQueryData { Query = "a" }, new FileAssertQueryData { Query = "b" }]
                },
                new FileAssertFileData { Pattern = "b-dup.yaml", Yaml = [new FileAssertQueryData { Query = "a" }] },
                new FileAssertFileData
                {
                    Pattern = "c-docs.yaml",
                    Yaml = [new FileAssertQueryData { Query = "a" }, new FileAssertQueryData { Query = "b", Count = 0 }]
                },
                new FileAssertFileData { Pattern = "d-yes.yaml", Yaml = [new FileAssertQueryData { Query = "flag" }] }
            ]
        });
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - only the file with the repeated key fails, and it names the key and its position
        Assert.Equal(2, context.ErrorMessages.Count);
        Assert.Equal("Test 'YamlContent' failed", context.ErrorMessages[0]);
        var message = context.ErrorMessages[1];
        Assert.Contains("b-dup.yaml' could not be parsed as a YAML document", message, StringComparison.Ordinal);
        Assert.Contains("Duplicate key a (line 2, column 1)", message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that content beyond a fixed limit (an oversize text file, an oversize XML document, an XML
    ///     document nested too deeply, an archive with too many entries, and an archive that expands past its
    ///     budget) fails only its own file with a message that names the limit, and that the files checked after
    ///     it are still checked.
    /// </summary>
    [Fact]
    public void Modeling_ContentLimits_OversizeAndOverNested_FailThatFileOnly()
    {
        // Arrange - one file per limit, and a healthy file last
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a-big.txt"), new string('a', 40_000));
        File.WriteAllText(tempDir.GetFilePath("b-big.xml"), "<a>" + new string('x', 2000) + "</a>");
        File.WriteAllText(tempDir.GetFilePath("c-deep.xml"), string.Concat(Enumerable.Repeat("<a>", 20)) + string.Concat(Enumerable.Repeat("</a>", 20)));
        using (var zip = ZipFile.Open(tempDir.GetFilePath("d-many.zip"), ZipArchiveMode.Create))
        {
            foreach (var i in Enumerable.Range(1, 9))
            {
                zip.CreateEntry($"f{i}.txt");
            }
        }

        using (var zip = ZipFile.Open(tempDir.GetFilePath("e-bomb.zip"), ZipArchiveMode.Create))
        {
            var payload = Enumerable.Repeat((byte)'a', 10 * 1024).ToArray();
            foreach (var name in new[] { "x1.txt", "x2.txt", "x3.txt" })
            {
                WriteEntry(zip, name, payload);
            }
        }

        File.WriteAllText(tempDir.GetFilePath("f-good.txt"), "hello");
        var limits = InputLimits.Small with { MaxContentBytes = 32 * 1024 };
        var textRule = new FileAssertRuleData { Contains = "a" };
        var innerText = new FileAssertZipData { Files = [new FileAssertFileData { Pattern = "*.txt", Text = [textRule] }] };
        var test = FileAssertTest.Create(
            new FileAssertTestData
            {
                Name = "Limits",
                Files =
                [
                    new FileAssertFileData { Pattern = "a-big.txt", Text = [new FileAssertRuleData { Contains = "a" }] },
                    new FileAssertFileData { Pattern = "b-big.xml", Xml = [new FileAssertQueryData { Query = "//a" }] },
                    new FileAssertFileData { Pattern = "c-deep.xml", Xml = [new FileAssertQueryData { Query = "//a" }] },
                    new FileAssertFileData { Pattern = "d-many.zip", Zip = innerText },
                    new FileAssertFileData { Pattern = "e-bomb.zip", Zip = innerText },
                    new FileAssertFileData { Pattern = "f-good.txt", Text = [new FileAssertRuleData { Contains = "absent-text" }] }
                ]
            },
            limits);
        using var context = Context.Create(["--silent"]);

        // Act - nothing may be thrown to the caller
        test.Run(context, tempDir.DirectoryPath);

        // Assert - one failure per file, in order, each naming its limit; the entries of the bomb after the budget
        // fail one by one; the healthy file was still checked
        Assert.Equal(8, context.ErrorMessages.Count);
        Assert.Equal("Test 'Limits' failed", context.ErrorMessages[0]);
        Assert.Contains("a-big.txt' could not be read as text: The text content exceeds the fixed limit of 32,768 bytes", context.ErrorMessages[1], StringComparison.Ordinal);
        Assert.Contains("b-big.xml' could not be parsed as an XML document: The XML document exceeds the fixed limit of 1,024 bytes", context.ErrorMessages[2], StringComparison.Ordinal);
        Assert.Contains("c-deep.xml' could not be parsed as an XML document: The XML document is nested deeper than the fixed limit of 5 levels", context.ErrorMessages[3], StringComparison.Ordinal);
        Assert.Contains("d-many.zip' could not be read as a zip archive: The zip archive holds 9 entries, more than the fixed limit of 8 entries", context.ErrorMessages[4], StringComparison.Ordinal);
        Assert.Contains("e-bomb.zip > x2.txt' could not be read as text: The expanded content of one zip archive exceeds the fixed limit of 16,384 bytes", context.ErrorMessages[5], StringComparison.Ordinal);
        Assert.Contains("e-bomb.zip > x3.txt' could not be read as text: ", context.ErrorMessages[6], StringComparison.Ordinal);
        Assert.Contains("f-good.txt' does not contain expected text 'absent-text'", context.ErrorMessages[7], StringComparison.Ordinal);
        Assert.All(
            context.ErrorMessages,
            message => Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that a PDF over the fixed size limit (on disk and as an entry of a zip archive) fails only its
    ///     own file with a message that names the limit, that the run continues with the files that follow it, and
    ///     that the exit code reports the failure.
    /// </summary>
    [Fact]
    public void Modeling_PdfSizeLimit_OversizeOnDiskAndInZip_FailThatFileOnly()
    {
        // Arrange - tiny synthetic files one byte over the small limit, a real PDF, and a failing healthy file last
        var limit = (int)InputLimits.Small.MaxPdfBytes;
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("a-big.pdf"), new byte[limit + 1]);
        using (var zip = ZipFile.Open(tempDir.GetFilePath("b-pack.zip"), ZipArchiveMode.Create))
        {
            WriteEntry(zip, "inner.pdf", new byte[limit + 1]);
        }

        File.WriteAllText(tempDir.GetFilePath("c-good.txt"), "hello");
        var pdfData = new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } };
        var test = FileAssertTest.Create(
            new FileAssertTestData
            {
                Name = "PdfLimit",
                Files =
                [
                    new FileAssertFileData { Pattern = "a-big.pdf", Pdf = pdfData },
                    new FileAssertFileData
                    {
                        Pattern = "b-pack.zip",
                        Zip = new FileAssertZipData { Files = [new FileAssertFileData { Pattern = "*.pdf", Pdf = pdfData }] }
                    },
                    new FileAssertFileData { Pattern = "c-good.txt", Text = [new FileAssertRuleData { Contains = "absent-text" }] }
                ]
            },
            InputLimits.Small);
        using var context = Context.Create(["--silent"]);

        // Act - nothing may be thrown to the caller
        test.Run(context, tempDir.DirectoryPath);

        // Assert - one failure per oversize file, each naming the limit; the next file was still checked
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(4, context.ErrorMessages.Count);
        Assert.Equal("Test 'PdfLimit' failed", context.ErrorMessages[0]);
        Assert.Contains("a-big.pdf' could not be read: The PDF file exceeds the fixed limit of 8,192 bytes", context.ErrorMessages[1], StringComparison.Ordinal);
        Assert.Contains("b-pack.zip > inner.pdf' could not be read: The PDF file exceeds the fixed limit of 8,192 bytes", context.ErrorMessages[2], StringComparison.Ordinal);
        Assert.Contains("c-good.txt' does not contain expected text 'absent-text'", context.ErrorMessages[3], StringComparison.Ordinal);
        Assert.All(
            context.ErrorMessages,
            message => Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Writes one entry with the given content to an archive that is being created.
    /// </summary>
    /// <param name="zip">The archive being created.</param>
    /// <param name="name">The name of the entry.</param>
    /// <param name="content">The bytes of the entry.</param>
    private static void WriteEntry(ZipArchive zip, string name, byte[] content)
    {
        using var stream = zip.CreateEntry(name).Open();
        stream.Write(content);
    }
}
