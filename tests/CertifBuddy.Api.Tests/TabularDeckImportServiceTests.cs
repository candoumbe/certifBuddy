using System.IO.Compression;
using System.Text;
using CertifBuddy.Application.UserCollections;
using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Api.Tests;

public sealed class TabularDeckImportServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CsvPreviewHandlesBomQuotedNewlinesAndPhysicalRowNumbers()
    {
        var service = CreateService();
        using var stream = CreateStream("\uFEFFQuestion;Answer\r\n\"What is a zone?\nGive an example\";A separate location\r\n");

        var preview = service.Preview(
            stream,
            "cards.csv",
            new TabularImportOptions(';'));

        Assert.Empty(preview.Errors);
        Assert.Equal(["Question", "Answer"], preview.Columns.Select(column => column.Name));
        var row = Assert.Single(preview.SampleRows);
        Assert.Equal(2, row.RowNumber);
        Assert.Equal("What is a zone?\nGive an example", row.Values[0]);
    }

    [Fact]
    public void CsvReaderRejectsMalformedQuotedFields()
    {
        var service = CreateService();
        using var stream = CreateStream("Question,Answer\n\"unfinished,answer\n");

        var preview = service.Preview(stream, "cards.csv", new TabularImportOptions(','));

        Assert.Contains(preview.Errors, error => error.Code == "malformed_csv");
    }

    [Fact]
    public void CsvReaderRejectsMoreThanMaximumRowsWithoutReturningPartialData()
    {
        var service = CreateService();
        var csv = "Question,Answer\n" + string.Concat(
            Enumerable.Repeat("question,answer\n", 2_001));
        using var stream = CreateStream(csv);

        var preview = service.Preview(stream, "cards.csv", new TabularImportOptions(','));

        Assert.Contains(preview.Errors, error => error.Code == "too_many_rows");
        Assert.Empty(preview.SampleRows);
    }

    [Fact]
    public void CsvReaderAcceptsMaximumRowCount()
    {
        var service = CreateService();
        var csv = "Question,Answer\n" + string.Concat(
            Enumerable.Repeat("question,answer\n", 2_000));
        using var stream = CreateStream(csv);

        var preview = service.Preview(stream, "cards.csv", new TabularImportOptions(','));

        Assert.Empty(preview.Errors);
        Assert.Equal(2_000, preview.DataRowCount);
        Assert.Equal(10, preview.SampleRows.Count);
    }

    [Fact]
    public void XlsxPreviewReadsSelectedWorksheetAndSparseColumns()
    {
        var service = CreateService();
        using var stream = CreateXlsx();

        var preview = service.Preview(
            stream,
            "cards.xlsx",
            new TabularImportOptions(SheetName: "Cards"));

        Assert.Empty(preview.Errors);
        Assert.Equal("Cards", preview.SheetName);
        Assert.Equal(["Question", "", ""], preview.Columns.Select(column => column.Name));
        Assert.Equal(["Question text", "", "Answer text"], Assert.Single(preview.SampleRows).Values);
    }

    [Fact]
    public void ImportCreatesUnapprovedCardsWithSourceRowProvenance()
    {
        var service = CreateService();
        using var stream = CreateStream("Question,Answer\nWhat is a zone?,A separate location\n");

        var result = service.Import(
            stream,
            "cards.csv",
            "user-a",
            "Imported cards",
            new TabularImportOptions(','),
            new TabularDeckColumnMapping(0, 1, null, null, null, null, null, null, "en"));

        Assert.True(result.IsValid);
        var deck = result.Deck!;
        Assert.Equal("Imported cards", deck.Title);
        Assert.Equal(PersonalDeckStatus.Draft, deck.Status);
        var card = Assert.Single(deck.Cards);
        Assert.False(card.IsApproved);
        Assert.True(card.IsIncluded);
        Assert.Equal("What is a zone?", card.Front);
        Assert.Equal("A separate location", card.Back);
        Assert.Equal("cards.csv", card.Provenance!.SourceName);
        Assert.Equal("row 2", card.Provenance.Locator);
        Assert.Equal("source", card.Provenance.AnswerOrigin);
    }

    [Fact]
    public void ImportRejectsInvalidRowWithoutProducingAnyDeck()
    {
        var service = CreateService();
        using var stream = CreateStream("Question,Answer\nValid question,Valid answer\nMissing answer,\n");

        var result = service.Import(
            stream,
            "cards.csv",
            "user-a",
            "Imported cards",
            new TabularImportOptions(','),
            new TabularDeckColumnMapping(0, 1, null, null, null, null, null, null, "en"));

        Assert.False(result.IsValid);
        Assert.Null(result.Deck);
        Assert.Contains(result.Errors, error => error.RowNumber == 3 && error.Code == "required_value");
    }

    [Fact]
    public void XlsxPreviewRequiresSheetSelectionWhenWorkbookHasMultipleWorksheets()
    {
        var service = CreateService();
        using var stream = CreateXlsx(includeSecondSheet: true);

        var preview = service.Preview(stream, "cards.xlsx", new TabularImportOptions());

        Assert.Equal(["Cards", "Other"], preview.SheetNames);
        Assert.Null(preview.SheetName);
        Assert.Empty(preview.Columns);
    }

    [Fact]
    public void XlsxPreviewReportsFormulasInsteadOfEvaluatingThem()
    {
        var service = CreateService();
        using var stream = CreateXlsx(includeFormula: true);

        var preview = service.Preview(
            stream,
            "cards.xlsx",
            new TabularImportOptions(SheetName: "Cards"));

        Assert.Contains(preview.Errors, error => error.Code == "formula_requires_value");
    }

    private static TabularDeckImportService CreateService() =>
        new(
            new TabularSourceReader(),
            new DeckJsonV1Parser(new FixedTimeProvider(Now)));

    private static MemoryStream CreateStream(string content) =>
        new(Encoding.UTF8.GetBytes(content));

    private static MemoryStream CreateXlsx(bool includeSecondSheet = false, bool includeFormula = false)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(
                archive,
                "xl/workbook.xml",
                includeSecondSheet
                    ? """
                      <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                        <sheets><sheet name="Cards" sheetId="1" r:id="rId1"/><sheet name="Other" sheetId="2" r:id="rId2"/></sheets>
                      </workbook>
                      """
                    : """
                      <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                        <sheets><sheet name="Cards" sheetId="1" r:id="rId1"/></sheets>
                      </workbook>
                      """);
            WriteEntry(
                archive,
                "xl/_rels/workbook.xml.rels",
                includeSecondSheet
                    ? """
                      <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                        <Relationship Id="rId1" Target="worksheets/sheet1.xml" Type="worksheet"/>
                        <Relationship Id="rId2" Target="worksheets/sheet2.xml" Type="worksheet"/>
                      </Relationships>
                      """
                    : """
                      <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                        <Relationship Id="rId1" Target="worksheets/sheet1.xml" Type="worksheet"/>
                      </Relationships>
                      """);
            var worksheet = includeFormula
                ? """
                  <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                    <sheetData>
                      <row r="1"><c r="A1" t="inlineStr"><is><t>Question</t></is></c></row>
                      <row r="2"><c r="A2" t="inlineStr"><is><t>Question text</t></is></c><c r="C2"><f>1+1</f><v>2</v></c></row>
                    </sheetData>
                  </worksheet>
                  """
                : """
                  <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                    <sheetData>
                      <row r="1"><c r="A1" t="inlineStr"><is><t>Question</t></is></c></row>
                      <row r="2"><c r="A2" t="inlineStr"><is><t>Question text</t></is></c><c r="C2" t="inlineStr"><is><t>Answer text</t></is></c></row>
                    </sheetData>
                  </worksheet>
                  """;
            WriteEntry(archive, "xl/worksheets/sheet1.xml", worksheet);
            if (includeSecondSheet)
            {
                WriteEntry(
                    archive,
                    "xl/worksheets/sheet2.xml",
                    """
                    <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                      <sheetData><row r="1"><c r="A1" t="inlineStr"><is><t>Other</t></is></c></row></sheetData>
                    </worksheet>
                    """);
            }
        }

        stream.Position = 0;
        return stream;
    }

    private static void WriteEntry(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(content);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
