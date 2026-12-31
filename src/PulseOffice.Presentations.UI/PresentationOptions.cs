using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed record PresentationOptions(int StartIndex = 0, bool Loop = false, bool WithPresenter = false)
{
    public IReadOnlyList<Slide>? Playlist { get; init; }

    public IShowMessages? Messages { get; init; }

    public Action<string, bool>? LinkFailed { get; init; }

    public bool Rehearse { get; init; }

    public bool WithoutAnimation { get; init; }

    public bool ManualAdvance { get; init; }

    public bool Kiosk { get; init; }

    public bool Windowed { get; init; }

    public int LoopPauseMs { get; init; }

    public int KioskRestartMs { get; init; }

    public string PenColor { get; init; } = "#E11D2E";

    public int MonitorIndex { get; init; } = -1;

    public Avalonia.Controls.Window? Editor { get; init; }

    public IShowScreenChoice ScreenChoice { get; init; } = new ShowScreenChoice();

    public string EndOfShowText { get; init; } = string.Empty;

    public PulseOffice.Localization.ITextCatalog? Texts { get; init; }

    public PulseOffice.Document.Forms.IFormControlInteraction? Forms { get; init; }

    public PulseOffice.UI.Controls.Forms.IFormControlFieldEditor? FieldEditor { get; init; }

    public Action<Slide, SlideElement>? ControlChanged { get; init; }

    public Func<string, Task>? RunMacro { get; init; }

    public ShowMediaOptions? Media { get; init; }

    public PulseOffice.UI.Controls.Links.ILinkTips? LinkTips { get; init; }

    public IDeckLinkTips? DeckLinkTips { get; init; }
}
