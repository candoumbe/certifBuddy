using System.Text.Json.Nodes;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class AvatarContractTests
{
    private const string PresetId = "preset-owl";

    [TestMethod]
    public void Storyboard_DefinesEightAnimationsForTheSevenApprovedFamilies()
    {
        CollectionAssert.AreEqual(
            new[] { "idle", "move", "appear", "disappear", "request", "think", "celebrate", "sleep" },
            AvatarStoryboard.Animations.Select(animation => animation.Id).ToArray());
        CollectionAssert.AreEqual(
            new[] { "idle", "move", "sleep" },
            AvatarStoryboard.Animations.Where(animation => animation.Loop).Select(animation => animation.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 80, 100, 100, 160, 280 }, AvatarStoryboard.Find("celebrate")!.FrameDurationsMs.ToArray());
        CollectionAssert.AreEqual(
            new[] { "preset-owl", "preset-fox", "preset-axolotl", "preset-sun", "preset-cat", "preset-dog", "preset-panda", "preset-gibbon", "preset-chameleon" },
            AvatarStoryboard.PresetIds.ToArray());
    }

    [TestMethod]
    [DataRow(CompanionCharacterState.Idle, "idle")]
    [DataRow(CompanionCharacterState.Question, "request")]
    [DataRow(CompanionCharacterState.NeedsReview, "think")]
    [DataRow(CompanionCharacterState.Difficult, "think")]
    [DataRow(CompanionCharacterState.Correct, "celebrate")]
    [DataRow(CompanionCharacterState.Easy, "celebrate")]
    public void AnimationFor_MapsEachCharacterStateToAStoryboardAnimation(CompanionCharacterState state, string expected)
    {
        Assert.AreEqual(expected, AvatarStoryboard.AnimationFor(state));
    }

    [TestMethod]
    [DataRow("preset-owl", true)]
    [DataRow("idle", true)]
    [DataRow("Preset-owl", false)]
    [DataRow("preset--owl", false)]
    [DataRow("preset-", false)]
    [DataRow("1preset", false)]
    [DataRow("", false)]
    public void IsStableIdentifier_AcceptsOnlyAsciiKebabCase(string value, bool expected)
    {
        Assert.AreEqual(expected, AvatarStoryboard.IsStableIdentifier(value));
    }

    [TestMethod]
    public void Timeline_Looping_WrapsAndReportsTimeUntilNextFrame()
    {
        var timeline = new AvatarAnimationTimeline([400, 200, 400, 150], loop: true);

        Assert.AreEqual(new AvatarFramePosition(0, false, TimeSpan.FromMilliseconds(400)), timeline.GetPosition(TimeSpan.Zero));
        Assert.AreEqual(new AvatarFramePosition(1, false, TimeSpan.FromMilliseconds(200)), timeline.GetPosition(TimeSpan.FromMilliseconds(400)));
        Assert.AreEqual(new AvatarFramePosition(3, false, TimeSpan.FromMilliseconds(1)), timeline.GetPosition(TimeSpan.FromMilliseconds(1149)));
        Assert.AreEqual(new AvatarFramePosition(0, false, TimeSpan.FromMilliseconds(390)), timeline.GetPosition(TimeSpan.FromMilliseconds(1160)));
        Assert.AreEqual(TimeSpan.FromMilliseconds(1150), timeline.Duration);
    }

    [TestMethod]
    public void Timeline_NonLooping_HoldsLastFrameOnceCompleted()
    {
        var timeline = new AvatarAnimationTimeline([60, 60, 80, 120], loop: false);

        Assert.AreEqual(2, timeline.GetPosition(TimeSpan.FromMilliseconds(150)).FrameIndex);
        Assert.AreEqual(new AvatarFramePosition(3, true, null), timeline.GetPosition(TimeSpan.FromMilliseconds(320)));
        Assert.AreEqual(new AvatarFramePosition(3, true, null), timeline.GetPosition(TimeSpan.FromHours(1)));
        Assert.AreEqual(0, timeline.GetPosition(TimeSpan.FromMilliseconds(-5)).FrameIndex);
    }

    [TestMethod]
    public void Timeline_RejectsEmptyOrNonPositiveDurations()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new AvatarAnimationTimeline([], loop: true));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AvatarAnimationTimeline([100, 0], loop: true));
    }

    [TestMethod]
    public void Parse_ValidManifest_ReturnsAnimationsInOrder()
    {
        var manifest = AvatarManifestReader.Parse(CreateManifest().ToJsonString(), PresetId);

        Assert.AreEqual(PresetId, manifest.PresetId);
        Assert.HasCount(8, manifest.Animations);
        var celebrate = manifest.GetAnimation("celebrate");
        Assert.IsFalse(celebrate.Loop);
        CollectionAssert.AreEqual(
            new[] { "celebrate/00.png", "celebrate/01.png", "celebrate/02.png", "celebrate/03.png", "celebrate/04.png" },
            celebrate.Frames.Select(frame => frame.Path).ToArray());
    }

    [TestMethod]
    public void Parse_OptionalMirrorSetting_DefaultsToFalseAndAcceptsBooleans()
    {
        var json = CreateManifest();
        Assert.IsFalse(AvatarManifestReader.Parse(json.ToJsonString(), PresetId).MirrorMoveWhenGoingLeft);

        json["mirrorMoveWhenGoingLeft"] = false;
        Assert.IsFalse(AvatarManifestReader.Parse(json.ToJsonString(), PresetId).MirrorMoveWhenGoingLeft);

        json["mirrorMoveWhenGoingLeft"] = true;
        Assert.IsTrue(AvatarManifestReader.Parse(json.ToJsonString(), PresetId).MirrorMoveWhenGoingLeft);
    }

    [TestMethod]
    public void Parse_InvalidMirrorSetting_IsRejected()
    {
        var json = CreateManifest();
        json["mirrorMoveWhenGoingLeft"] = "true";
        Assert.ThrowsExactly<AvatarAssetException>(() => AvatarManifestReader.Parse(json.ToJsonString(), PresetId));

        json["mirrorMoveWhenGoingLeft"] = null;
        Assert.ThrowsExactly<AvatarAssetException>(() => AvatarManifestReader.Parse(json.ToJsonString(), PresetId));
    }

    [TestMethod]
    public void Parse_MissingRequiredAnimation_ReportsItExplicitly()
    {
        var json = CreateManifest();
        var animations = json["animations"]!.AsArray();
        animations.RemoveAt(animations.Count - 1);

        var exception = Assert.ThrowsExactly<AvatarAssetException>(() => AvatarManifestReader.Parse(json.ToJsonString(), PresetId));

        StringAssert.Contains(exception.Message, "animation requise absente « sleep »");
    }

    [TestMethod]
    public void Parse_ContractViolations_AreAllReported()
    {
        var json = CreateManifest();
        json["contractVersion"] = "2.0.0";
        json["logicalWidth"] = 16;
        var firstFrame = json["animations"]![0]!["frames"]![0]!;
        firstFrame["path"] = "../idle/00.png";
        firstFrame["durationMs"] = 0;
        firstFrame["rgbaSha256"] = "ABC";

        var message = Assert.ThrowsExactly<AvatarAssetException>(() => AvatarManifestReader.Parse(json.ToJsonString(), PresetId)).Message;

        StringAssert.Contains(message, "version de contrat non prise en charge (2.0.0)");
        StringAssert.Contains(message, "dimensions 16x32");
        StringAssert.Contains(message, "chemin de frame invalide ou dupliqué « ../idle/00.png »");
        StringAssert.Contains(message, "durée non positive");
        StringAssert.Contains(message, "empreinte SHA-256 invalide");
    }

    [TestMethod]
    public void Parse_ManifestOfAnotherPreset_IsRejected()
    {
        var exception = Assert.ThrowsExactly<AvatarAssetException>(
            () => AvatarManifestReader.Parse(CreateManifest().ToJsonString(), "preset-fox"));

        StringAssert.Contains(exception.Message, "« preset-owl » au lieu de « preset-fox »");
    }

    [TestMethod]
    [DataRow("{")]
    [DataRow("null")]
    [DataRow("""{"contractVersion":"1.0.0"}""")]
    public void Parse_MalformedOrIncompleteJson_IsADiagnosticNotACrash(string json)
    {
        Assert.ThrowsExactly<AvatarAssetException>(() => AvatarManifestReader.Parse(json, PresetId));
    }

    [TestMethod]
    public void Parse_UnknownPropertyOrNullFrame_IsRejected()
    {
        var unknown = CreateManifest();
        unknown["extra"] = true;
        var nullFrame = CreateManifest();
        nullFrame["animations"]![0]!["frames"]!.AsArray()[0] = null;

        Assert.ThrowsExactly<AvatarAssetException>(() => AvatarManifestReader.Parse(unknown.ToJsonString(), PresetId));
        var message = Assert.ThrowsExactly<AvatarAssetException>(() => AvatarManifestReader.Parse(nullFrame.ToJsonString(), PresetId)).Message;
        StringAssert.Contains(message, "animation ou frame nulle");
    }

    internal static JsonObject CreateManifest(string presetId = PresetId)
    {
        var animations = new JsonArray();
        foreach (var spec in AvatarStoryboard.Animations)
        {
            var frames = new JsonArray();
            for (var index = 0; index < spec.FrameDurationsMs.Count; index++)
            {
                frames.Add(new JsonObject
                {
                    ["path"] = $"{spec.Id}/{index:D2}.png",
                    ["durationMs"] = spec.FrameDurationsMs[index],
                    ["rgbaSha256"] = new string('0', 64),
                });
            }

            animations.Add(new JsonObject { ["id"] = spec.Id, ["loop"] = spec.Loop, ["frames"] = frames });
        }

        return new JsonObject
        {
            ["contractVersion"] = "1.0.0",
            ["presetId"] = presetId,
            ["logicalWidth"] = 32,
            ["logicalHeight"] = 32,
            ["source"] = new JsonObject { ["tool"] = "atelier", ["toolVersion"] = "0.2.0", ["recipe"] = "r.recipe" },
            ["animations"] = animations,
        };
    }
}
