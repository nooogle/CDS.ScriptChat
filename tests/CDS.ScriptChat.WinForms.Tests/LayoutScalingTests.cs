using System.Drawing;

using AwesomeAssertions;

using CDS.ScriptChat.WinForms;

namespace CDS.ScriptChat.WinForms.Tests;

/// <summary>
/// Checks that the layouts hold together at larger scales. The controls scale by font, so a larger
/// font reproduces what a high-DPI display does without needing one.
/// </summary>
[TestClass]
[TestCategory("Designer")]
public sealed class LayoutScalingTests
{
    private const string LongStatus =
        "The connection test failed because the provider did not accept the key. Check that it was " +
        "copied in full, that it belongs to the provider chosen above, and that it has not expired.";

    [TestMethod]
    [DataRow(9F)]
    [DataRow(13.5F)]
    [DataRow(18F)]
    public void SettingsForm_AtAnyScale_ShowsEveryControlInFull(float fontSize)
    {
        using var font = new Font("Segoe UI", fontSize);
        using var form = new ScriptChatSettingsForm();
        ShowAtScale(form, font);

        StatusLabel(form).Text = LongStatus;
        form.PerformLayout();

        LayoutProblems(form).Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(9F)]
    [DataRow(18F)]
    public void SettingsForm_AtItsMinimumSize_StillShowsEveryControlInFull(float fontSize)
    {
        using var font = new Font("Segoe UI", fontSize);
        using var form = new ScriptChatSettingsForm();
        ShowAtScale(form, font);

        form.Size = form.MinimumSize;
        form.PerformLayout();

        form.MinimumSize.Should().NotBe(Size.Empty);
        LayoutProblems(form).Should().BeEmpty();
    }

    [TestMethod]
    public void SettingsForm_Widened_GivesTheExtraWidthToTheInputs()
    {
        using var form = new ScriptChatSettingsForm();
        form.PerformLayout();
        var apiKey = form.Controls.Find("_apiKeyTextBox", searchAllChildren: true).Single();
        int before = apiKey.Width;

        form.Width += 200;
        form.PerformLayout();

        form.FormBorderStyle.Should().Be(FormBorderStyle.Sizable);
        apiKey.Width.Should().Be(before + 200);
    }

    [TestMethod]
    public void SettingsForm_EnterKey_IsNotBoundToAButton()
    {
        using var form = new ScriptChatSettingsForm();

        // Bound to Close, it threw away a key the user had just typed.
        form.AcceptButton.Should().BeNull();
    }

    [TestMethod]
    public void SettingsForm_LongStatusMessage_WrapsRatherThanRunningOffTheEdge()
    {
        using var form = new ScriptChatSettingsForm();
        var status = StatusLabel(form);
        status.Text = "Short.";
        form.PerformLayout();
        int oneLine = status.Height;

        status.Text = LongStatus;
        form.PerformLayout();

        status.Height.Should().BeGreaterThan(oneLine);
    }

    [TestMethod]
    [DataRow(9F, 400)]
    [DataRow(9F, 280)]
    [DataRow(13.5F, 420)]
    [DataRow(18F, 800)]
    [DataRow(18F, 560)]
    public void HostPanel_AtAnyScale_ShowsTheWholeHeader(float fontSize, int width)
    {
        using var font = new Font("Segoe UI", fontSize);
        using var form = new Form();
        var panel = new ScriptChatHostPanel { Dock = DockStyle.Fill };
        form.Controls.Add(panel);
        ShowAtScale(form, font);

        form.ClientSize = new Size(width, 600);

        LayoutProblems(panel).Should().BeEmpty();
    }

    /// <summary>
    /// Shows the form off-screen, then applies the font. WinForms only rescales a form's contents
    /// on a font change once they are visible.
    /// </summary>
    private static void ShowAtScale(Form form, Font font)
    {
        form.ShowInTaskbar = false;
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-20_000, -20_000);
        form.Show();
        form.Font = font;
    }

    private static Control StatusLabel(Control root) =>
        root.Controls.Find("_statusLabel", searchAllChildren: true).Single();

    /// <summary>Describes every control that is cut off by its parent, too small, or overlapped.</summary>
    private static List<string> LayoutProblems(Control parent)
    {
        List<string> problems = [];
        Control[] children = [.. parent.Controls.Cast<Control>().Where(c => c.Visible && c.Name.StartsWith('_') && c.Width > 0 && c.Height > 0)];

        foreach (var child in children)
        {
            if (!parent.ClientRectangle.Contains(child.Bounds))
            {
                problems.Add($"{child.Name} {child.Bounds} is cut off by {parent.Name} {parent.ClientRectangle}");
            }

            if (child is Button button && (button.Width < button.PreferredSize.Width || button.Height < button.PreferredSize.Height))
            {
                problems.Add($"{child.Name} {child.Size} is too small for its text, which needs {button.PreferredSize}");
            }

            foreach (var other in children.Where(o => string.CompareOrdinal(o.Name, child.Name) > 0 && o.Bounds.IntersectsWith(child.Bounds)))
            {
                problems.Add($"{child.Name} {child.Bounds} overlaps {other.Name} {other.Bounds}");
            }

            // Only this library's own containers: a combo box's inner edit control is not ours to check.
            if (child is Panel or ContainerControl)
            {
                problems.AddRange(LayoutProblems(child));
            }
        }

        return problems;
    }
}
