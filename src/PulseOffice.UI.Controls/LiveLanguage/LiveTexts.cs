using System.Runtime.CompilerServices;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.LiveLanguage;

public interface ILiveTexts
{
    void Follow(Control control, Action apply);

    void Name(Control control, Func<ITextCatalog, string> name);

    void NameAndTip(Control control, Func<ITextCatalog, string> text);
}

public sealed class LiveTexts(ITextCatalog texts) : ILiveTexts
{
    private readonly ConditionalWeakTable<Control, Follower> _followers = [];

    public void Follow(Control control, Action apply)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(apply);
        apply();
        if (_followers.TryGetValue(control, out var existing))
        {
            existing.Add(apply);
            return;
        }
        _followers.Add(control, new Follower(control, texts, apply));
    }

    public void Name(Control control, Func<ITextCatalog, string> name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Follow(control, () => AutomationProperties.SetName(control, name(texts)));
    }

    public void NameAndTip(Control control, Func<ITextCatalog, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Follow(control, () =>
        {
            var shown = text(texts);
            AutomationProperties.SetName(control, shown);
            ToolTip.SetTip(control, shown);
        });
    }

    private sealed class Follower
    {
        private readonly ITextCatalog _texts;
        private readonly List<Action> _applies;
        private bool _listening;

        public Follower(Control control, ITextCatalog texts, Action apply)
        {
            _texts = texts;
            _applies = [apply];
            control.AttachedToVisualTree += (_, _) => { Listen(); Apply(); };
            control.DetachedFromVisualTree += (_, _) => Stop();
            if (control.IsAttachedToVisualTree()) Listen();
        }

        public void Add(Action apply) => _applies.Add(apply);

        private void Listen()
        {
            if (_listening) return;
            _texts.LanguageChanged += OnLanguageChanged;
            _listening = true;
        }

        private void Stop()
        {
            _texts.LanguageChanged -= OnLanguageChanged;
            _listening = false;
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) Apply();
            else Avalonia.Threading.Dispatcher.UIThread.Post(Apply);
        }

        private void Apply()
        {
            foreach (var apply in _applies.ToList()) apply();
        }
    }
}
