# Windows confirmation before 0.23.0 (2026-12-22)

Build: pulse23c on the Windows 11 VM. Italian keyboard layout.

| Item | Result | Note |
|---|---|---|
| 1. Font kept on new paragraph, auto-capital and autocorrect (English) | PASS | Arial 30 kept on "Next line" and on "teh word" corrected to "The word" |
| 2. Decimal point in English | PASS | Line spacing box "1.0", size list shows "10.5" |
| 3. Ctrl+Shift+0 subscript (Italian) | FAIL | Neither SendKeys (^+0, ^=) nor keybd_event (Ctrl+Shift+VK 0x30) toggles subscript; Ctrl+B by keybd_event works on the same selection; no shortcut dispatcher line in the log (release log level) |
| 4. New window, move document, tear-off, Ctrl+Q | FAIL | Window left behind shows its document and ribbon at once: PASS. Dragging a tab of an inactive window did not tear it off; the same drag repeated with the window active did. Ctrl+Q with two windows: process ended in about 1 s, relaunch opens, but two ERR lines at exit: ObjectDisposedException 'IServiceProvider' from CommandingComposition line 54 via RecentDocuments.get_Items, StartView.FillRecent, ShellWindow.ShowWelcome. Ctrl+Q with one window: clean |
| 5. Touch density, drawer, palette "densita" | PASS | Drawer opens, third level (Formato > Paragrafo items) shows whole words; palette lists "Aspetto > Densita dell'interfaccia" and it opens Settings at Aspetto (Enter on the first result "Impostazioni" opens at Generale) |
| 6. Singular loss message | PASS | "w23gtheme.odp salvato — 1 funzionalita non conservata dal formato" |
