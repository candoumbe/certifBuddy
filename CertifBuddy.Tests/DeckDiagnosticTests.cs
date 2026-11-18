using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckDiagnosticTests
{
    [TestMethod]
    public void Validator_IdentifiesInvalidImageDeclarationsAndCumulativeSize()
    {
        var image = new DeckImageV2("IMG", DeckSection.Question, "", null, CardImageTestData.Png);
        var card = new DeckCardV2("Q1", null, "Q", "A", [image], []);
        var deck = new DeckV2("ROOT", "Deck", null, [card]);
        var exception = Assert.ThrowsExactly<InvalidDataException>(() => DeckV2Validator.Validate(deck));
        Assert.AreEqual("ELEMENT_INVALID", DeckDiagnostics.Get(exception)!.Code);
        Assert.AreEqual("Q1", DeckDiagnostics.Get(exception)!.Card!.Uid);

        var padded = new byte[DeckV2Parser.MaximumImageBytes];
        CardImageTestData.Png.CopyTo(padded, 0);
        var images = Enumerable.Range(0, 13).Select(index =>
            (DeckElementV2)new DeckImageV2($"IMG{index}", DeckSection.Question, "image.png", null, padded)).ToArray();
        exception = Assert.ThrowsExactly<InvalidDataException>(() =>
            DeckV2Validator.Validate(deck with { Cards = [card with { Elements = images }] }));
        Assert.AreEqual("IMAGE_TOTAL_SIZE_EXCEEDED", DeckDiagnostics.Get(exception)!.Code);
    }

    [TestMethod]
    public void DecoderFailures_DistinguishUnavailableRuntimeFromInvalidImage()
    {
        Assert.AreEqual("IMAGE_DECODER_UNAVAILABLE",
            CardImageValidator.ClassifyDecoderFailure(new DllNotFoundException())!.Code);
        Assert.AreEqual("IMAGE_DECODER_UNAVAILABLE",
            CardImageValidator.ClassifyDecoderFailure(new TypeInitializationException("Decoder", new PlatformNotSupportedException()))!.Code);
        Assert.AreEqual("IMAGE_INVALID", CardImageValidator.ClassifyDecoderFailure(new ArgumentException())!.Code);
        Assert.IsNull(CardImageValidator.ClassifyDecoderFailure(new InvalidOperationException()));
    }

    [TestMethod]
    public void Parser_AttachesStableCodesAndOneBasedSourcePositions()
    {
        var exception = Assert.ThrowsExactly<DeckSourceException>(() =>
            new DeckV2Parser().Parse("schemaVersion: 3"u8, Path.GetTempPath()));
        var diagnostic = DeckDiagnostics.Get(exception)!;
        Assert.AreEqual("SCHEMA_VERSION_UNSUPPORTED", diagnostic.Code);
        Assert.AreEqual("$.schemaVersion", diagnostic.Path);
        Assert.AreEqual(1, diagnostic.Line);
        Assert.AreEqual(16, diagnostic.Column);
    }
}
