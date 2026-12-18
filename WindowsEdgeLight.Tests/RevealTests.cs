using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using NUnit.Framework;
using Windows.Win32.UI.Accessibility;

namespace WindowsEdgeLight.Tests;

[TestFixture]
public class RevealPolicyTests
{
    [TestCase(0x41, false, false, false, false, true)]
    [TestCase(0x08, false, false, false, false, true)]
    [TestCase(0x2E, false, false, false, false, true)]
    [TestCase(0x0D, false, false, false, false, true)]
    [TestCase(0x20, false, false, false, false, true)]
    [TestCase(0xE5, false, false, false, false, true)]
    [TestCase(0xE7, false, false, false, false, true)]
    [TestCase(0x41, true, true, false, true, true)]
    [TestCase(0x41, true, false, false, false, false)]
    [TestCase(0x41, false, true, false, false, false)]
    [TestCase(0x41, false, false, true, false, false)]
    [TestCase(0x25, false, false, false, false, false)]
    [TestCase(0x09, false, false, false, false, false)]
    [TestCase(0x70, false, false, false, false, false)]
    [TestCase(0x10, false, false, false, false, false)]
    public void TypingClassificationExcludesNavigationAndShortcuts(int key, bool control, bool alt, bool windows, bool rightAlt, bool expected) =>
        Assert.That(RevealPolicy.IsTypingKey((uint)key, control, alt, windows, rightAlt), Is.EqualTo(expected));

    [Test]
    public void HoldFadeAndRenewedTypingUseLastActivity()
    {
        Assert.That(RevealPolicy.Strength(3500, 1000), Is.EqualTo(1));
        Assert.That(RevealPolicy.Strength(3750, 1000), Is.EqualTo(0.5));
        Assert.That(RevealPolicy.Strength(4000, 1000), Is.Zero);
        Assert.That(RevealPolicy.Strength(4250, 1000), Is.Zero);
        Assert.That(RevealPolicy.Strength(3750, 3700), Is.EqualTo(1));
    }

    [Test]
    public void DelayedResultsCannotCrossFocusGenerationOrAgeLimit()
    {
        Assert.That(RevealPolicy.IsCurrent(1200, 1000, 4, 4), Is.True);
        Assert.That(RevealPolicy.IsCurrent(1200, 1000, 4, 5), Is.False);
        Assert.That(RevealPolicy.IsCurrent(1251, 1000, 4, 4), Is.False);
        Assert.That(RevealPolicy.IsCurrent(999, 1000, 4, 4), Is.False);
    }

    [Test]
    public void AccessibilityStartupAndRepeatedAnnouncementsDoNotCancelTyping()
    {
        (nint Window, int Object, int Child) input = (10, -4, 1);
        Assert.That(RevealPolicy.ShouldInvalidateFocus(false, null, input), Is.False);
        Assert.That(RevealPolicy.ShouldInvalidateFocus(false, input, input), Is.False);
        Assert.That(RevealPolicy.ShouldInvalidateFocus(false, input, (10, -4, 2)), Is.True);
        Assert.That(RevealPolicy.ShouldInvalidateFocus(true, null, input), Is.True);
    }

    [Test]
    public void PhysicalPositionConvertsUsingEachMonitorOriginAndScale()
    {
        Assert.That(RevealPolicy.ToLocal(new Point(-1770, -250), -1920, -400, 1.5, 2),
            Is.EqualTo(new Point(100, 75)));
        Assert.That(RevealPolicy.ToLocal(new Point(2000, 200), 1920, 0, 1, 1.25),
            Is.EqualTo(new Point(80, 160)));
    }

    [Test]
    public void OlderSettingsEnableTypingRevealAndExplicitOptOutRoundTrips()
    {
        Assert.That(JsonSerializer.Deserialize<AppSettings>("{\"Brightness\":0.7}")!.TypingRevealEnabled, Is.True);
        var saved = JsonSerializer.Serialize(new AppSettings { TypingRevealEnabled = false });
        Assert.That(JsonSerializer.Deserialize<AppSettings>(saved)!.TypingRevealEnabled, Is.False);
    }
}

[TestFixture]
public class AutomationCaretWorkerTests
{
    [Test]
    public void UnsupportedTextPattern2FallsBackToTextPattern()
    {
        var legacyPattern = new object();
        var requested = new List<UIA_PATTERN_ID>();

        var (pattern, supportsCaretRange) = AutomationCaretWorker.GetTextPattern(id =>
        {
            requested.Add(id);
            if (id == UIA_PATTERN_ID.UIA_TextPattern2Id)
                throw new COMException("Pattern not supported", unchecked((int)0x80040204));
            return legacyPattern;
        });

        Assert.That(requested, Is.EqualTo(new[] { UIA_PATTERN_ID.UIA_TextPattern2Id, UIA_PATTERN_ID.UIA_TextPatternId }));
        Assert.That(pattern, Is.SameAs(legacyPattern));
        Assert.That(supportsCaretRange, Is.False);
    }

    [Test]
    public void DisabledElementErrorPropagatesWithoutTryingTextPattern()
    {
        var failure = new COMException("Element not enabled", unchecked((int)0x80040200));
        var thrown = Assert.Throws<COMException>(() => AutomationCaretWorker.GetTextPattern(id =>
        {
            Assert.That(id, Is.EqualTo(UIA_PATTERN_ID.UIA_TextPattern2Id));
            throw failure;
        }));

        Assert.That(thrown, Is.SameAs(failure));
    }
}

[TestFixture, Apartment(ApartmentState.STA)]
public class RevealRenderingTests
{
    [Test]
    public void SimultaneousHolesStayTransparentWhenOverlappingAndDuringFade()
    {
        var mask = RevealMask.Create(new Size(400, 200), new Point(100, 100), new Point(160, 100), 100, 0.5);
        var pixels = Render(mask);
        Assert.That(Alpha(pixels, 100, 100), Is.Zero, "Mouse-only area");
        Assert.That(Alpha(pixels, 130, 100), Is.Zero, "Overlap must not refill the mouse hole");
        Assert.That(Alpha(pixels, 180, 100), Is.InRange(126, 129), "Only typing fades");
        Assert.That(Alpha(pixels, 300, 100), Is.EqualTo(255), "The rest of the light must not fade");
    }

    [Test]
    public void RemovingEitherRevealPreservesTheOther()
    {
        var typingOnly = Render(RevealMask.Create(new Size(400, 200), null, new Point(160, 100), 100, 1));
        Assert.That(Alpha(typingOnly, 160, 100), Is.Zero);
        Assert.That(Alpha(typingOnly, 80, 100), Is.EqualTo(255));

        var mouseOnly = Render(RevealMask.Create(new Size(400, 200), new Point(100, 100), null, 100, 0));
        Assert.That(Alpha(mouseOnly, 100, 100), Is.Zero);
        Assert.That(Alpha(mouseOnly, 180, 100), Is.EqualTo(255));
    }

    [Test]
    public void ContainerMaskRemovesShadowAsWellAsFrameFill()
    {
        var light = new Grid { Width = 400, Height = 200 };
        light.Children.Add(new System.Windows.Shapes.Rectangle
        {
            Width = 200, Height = 100, Fill = Brushes.White,
            Effect = new DropShadowEffect { BlurRadius = 76, ShadowDepth = 0, Opacity = 1, Color = Colors.White }
        });
        byte[] before = RenderElement(light);
        Assert.That(Alpha(before, 90, 100), Is.GreaterThan(0), "Test point must contain glow before masking");
        light.OpacityMask = RevealMask.Create(new Size(400, 200), null, new Point(100, 100), 100, 1);
        byte[] after = RenderElement(light);
        Assert.That(Alpha(after, 90, 100), Is.Zero, "Glow must not leak into typing hole");
        Assert.That(Alpha(after, 110, 100), Is.Zero, "Frame fill must also be removed");
        Assert.That(Alpha(after, 200, 100), Is.EqualTo(255));
    }

    private static byte[] Render(DrawingBrush? mask) =>
        RenderElement(new Grid { Width = 400, Height = 200, Background = Brushes.White, OpacityMask = mask });

    private static byte[] RenderElement(FrameworkElement element)
    {
        element.Measure(new Size(400, 200));
        element.Arrange(new Rect(0, 0, 400, 200));
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap(400, 200, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var pixels = new byte[400 * 200 * 4];
        bitmap.CopyPixels(pixels, 400 * 4, 0);
        return pixels;
    }

    private static byte Alpha(byte[] pixels, int x, int y) => pixels[(y * 400 + x) * 4 + 3];
}
