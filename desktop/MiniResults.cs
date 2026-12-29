namespace WordwellDesktop;

internal sealed partial class MiniForm
{
    private int ResultWidth => Math.Max(110, resultViewport.ClientSize.Width - 20 - result.Padding.Horizontal - 4);

    private void ResizeResultLabels()
    {
        foreach (Control label in result.Controls) label.MaximumSize = new Size(ResultWidth, 0);
        result.PerformLayout();
        resultViewport.RefreshExtent();
    }

    private void ClearResult()
    {
        result.SuspendLayout();
        while (result.Controls.Count > 0) result.Controls[0].Dispose();
    }

    private void ResultLabel(string text, Font font, Color color, int gap = 5)
    {
        result.Controls.Add(new Label {
            Text = text, Font = font, ForeColor = color, BackColor = result.BackColor,
            AutoSize = true, MaximumSize = new Size(ResultWidth, 0),
            Margin = new Padding(0, 0, 0, gap)
        });
    }

    private void FinishResult()
    {
        result.ResumeLayout(true);
        resultViewport.RefreshExtent();
        resultViewport.ScrollToOffset(0);
    }

    private void ShowHint()
    {
        ClearResult();
        var p = Palette.For(dark);
        ResultLabel("Quick dictionary", WordwellFonts.Get("Georgia", 17), p.Ink, 12);
        ResultLabel("Type a word to see definitions and related words.", WordwellFonts.Get("Segoe UI", 11), p.Muted, 12);
        ResultLabel("Enter selects a result · Esc closes search", WordwellFonts.Get("Segoe UI", 11), p.Muted, 12);
        ResultLabel(shortcut, WordwellFonts.Get("Segoe UI", 11), p.Muted);
        FinishResult();
        copy.Enabled = false;
        copy.Visible = false;
        full.Enabled = true;
    }

    private void Display(string word)
    {
        var senses = dictionary.Lookup(word);
        displayed = senses.Length > 0 ? word : "";
        var p = Palette.For(dark);
        ClearResult();
        ResultLabel(word, WordwellFonts.Get("Georgia", 20), p.Ink, 8);
        if (senses.Length == 0)
            ResultLabel("No exact match. Try another spelling.", WordwellFonts.Get("Segoe UI", 11), p.Muted);
        else
        {
            for (int i = 0; i < senses.Length; i++)
            {
                var s = senses[i];
                ResultLabel(s.Part + " · " + (i + 1), WordwellFonts.Get("Georgia", 11, FontStyle.Italic), p.Accent, 3);
                ResultLabel(s.Definition, WordwellFonts.Get("Segoe UI", 11), p.Ink, 3);
                if (s.Examples.Length > 0)
                    ResultLabel("“" + s.Examples[0] + "”", WordwellFonts.Get("Georgia", 10, FontStyle.Italic), p.Muted, 12);
            }
            var related = senses.SelectMany(s => s.Synonyms).Distinct().Take(6).ToArray();
            if (related.Length > 0)
                ResultLabel("Related: " + string.Join(", ", related), WordwellFonts.Get("Segoe UI", 10), p.Muted);
        }
        FinishResult();
        copy.Enabled = displayed.Length > 0;
        copy.Visible = displayed.Length > 0;
    }
}
