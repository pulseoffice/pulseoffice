using PulseOffice.Formats.Intake;
using PulseOffice.Documents;
using PulseOffice.Foundation.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PulseOffice.Diagnostics;
using PulseOffice.Platform;
using PulseOffice.Remote;
using PulseOffice.Remote.Cloud;
using PulseOffice.Sheets;
using PulseOffice.Settings;
using PulseOffice.Foundation.Windowing;
using PulseOffice.Shell;
using PulseOffice.Shell.Surfaces;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Formats;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.OpenXml;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Formats.Pdf;
using PulseOffice.Printing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Document.Forms;
using PulseOffice.Security;
using PulseOffice.Text.Scripts;
using PulseOffice.Text.Spelling;
using PulseOffice.Text.Spelling.Hunspell;
using PulseOffice.Sheets.UI;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Theming;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.Text.Rich;
using Avalonia;

namespace PulseOffice.Desktop.Composition;

internal static class SharedControlsComposition
{
    public static IServiceCollection AddSharedControls(this IServiceCollection services)
    {
        services.AddSingleton<PulseOffice.UI.Controls.Shapes.IObjectNudgeBindings, PulseOffice.UI.Controls.Shapes.RegistryObjectNudgeBindings>();
        services.AddSingleton<PulseOffice.UI.Controls.Shapes.IObjectNudgeKeys>(provider => new PulseOffice.UI.Controls.Shapes.ObjectNudgeKeys(
            provider.GetRequiredService<PulseOffice.UI.Controls.Shapes.IObjectNudgeCommands>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Shapes.IObjectNudgeBindings>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Shortcuts.IShortcutCapture>()));
        services.AddSingleton<PulseOffice.UI.Controls.Shapes.IObjectNudgeCommands, PulseOffice.UI.Controls.Shapes.ObjectNudgeCommands>();
        services.AddSingleton<ObjectNudgeCommandSets>();
        services.AddSingleton<PulseOffice.UI.Controls.Shapes.IRecentShapes>(_ => new PulseOffice.UI.Controls.Shapes.RecentShapes());
        services.AddSingleton<PulseOffice.UI.Controls.Shapes.IShapeChooser, PulseOffice.UI.Controls.Shapes.ShapeChooser>();
        services.AddSingleton<PulseOffice.UI.Controls.Shapes.IConnectorSitesDialog, PulseOffice.UI.Controls.Shapes.ConnectorSitesDialog>();
        services.AddSingleton<PulseOffice.UI.Controls.Rulers.IParagraphRuler, PulseOffice.UI.Controls.Rulers.ParagraphRuler>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IObjectNames, PulseOffice.UI.Controls.Objects.ObjectNames>();
        services.AddSingleton<PulseOffice.UI.Controls.LiveLanguage.ILiveTexts, PulseOffice.UI.Controls.LiveLanguage.LiveTexts>();
        services.AddSingleton<PulseOffice.UI.Controls.Accessibility.IScrollBarAutomationNames, PulseOffice.UI.Controls.Accessibility.ScrollBarAutomationNames>();
        services.AddSingleton<PulseOffice.UI.Controls.Accessibility.IContentAutomationNames, PulseOffice.UI.Controls.Accessibility.ContentAutomationNames>();
        services.AddSingleton<PulseOffice.UI.Controls.Accessibility.IAutomationNameChanges, PulseOffice.UI.Controls.Accessibility.AutomationNameChanges>();
        services.AddSingleton<PulseOffice.UI.Controls.Accessibility.ILiveAnnouncements, PulseOffice.UI.Controls.Accessibility.LiveAnnouncements>();
        services.AddSingleton<PulseOffice.UI.Controls.Accessibility.IStepButtonAutomationNames, PulseOffice.UI.Controls.Accessibility.StepButtonAutomationNames>();
        services.AddSingleton<PulseOffice.UI.Controls.Notifications.INotificationOrigin>(provider =>
            new PulseOffice.Shell.FocusedNotificationOrigin(provider.GetRequiredService<PulseOffice.Shell.IShellWindowFocus>));
        services.AddSingleton<PulseOffice.UI.Controls.Notifications.INotificationCenter>(provider => new PulseOffice.UI.Controls.Notifications.NotificationCenter(
            provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<PulseOffice.UI.Controls.Notifications.INotificationOrigin>()));
        services.AddSingleton<PulseOffice.UI.Controls.Notifications.INotificationHistory, PulseOffice.UI.Controls.Notifications.NotificationHistory>();
        services.AddSingleton<IStatusBarService, StatusBarService>();
        services.AddSingleton<IUnsavedWorkRegistry, UnsavedWorkRegistry>();
        services.AddSingleton<IDialogHostFactory, DialogHostFactory>();
        services.AddSingleton(provider => provider.GetRequiredService<IDialogHostFactory>().Create());
        services.AddSingleton<IForegroundDialogs, ForegroundDialogs>();
        services.AddSingleton<PulseOffice.Shell.FocusedDialogs>();
        services.AddSingleton<IDialogService>(s => s.GetRequiredService<PulseOffice.Shell.FocusedDialogs>());
        services.AddSingleton<PulseOffice.UI.Controls.Popovers.IPromptAnchor, PulseOffice.UI.Controls.Popovers.PromptAnchor>();
        services.AddSingleton<PulseOffice.UI.Controls.Popovers.IMenuRoom, PulseOffice.UI.Controls.Popovers.MenuRoom>();
        services.AddSingleton<PulseOffice.UI.Controls.Popovers.IPopoverService, PulseOffice.UI.Controls.Popovers.PopoverService>();
        services.AddSingleton<ITabbedForms, TabbedForms>();
        services.AddSingleton<PulseOffice.UI.Controls.Panels.IFormSectionsPanels, PulseOffice.UI.Controls.Panels.FormSectionsPanels>();
        services.AddSingleton<PulseOffice.UI.Controls.Galleries.IGalleryNavigator, PulseOffice.UI.Controls.Galleries.GalleryNavigator>();
        services.AddSingleton<PulseOffice.UI.Controls.Themes.IThemePaletteGallery, PulseOffice.UI.Controls.Themes.ThemePaletteGallery>();
        services.AddSingleton<PulseOffice.UI.Controls.Preview.IDebounceTimerFactory, PulseOffice.UI.Controls.Preview.DispatcherDebounceTimerFactory>();
        services.AddSingleton<PulseOffice.Document.Pages.IPageSketchLayout, PulseOffice.Document.Pages.PageSketchLayout>();
        services.AddSingleton<PulseOffice.UI.Controls.Tables.ITableStyleGallery, PulseOffice.UI.Controls.Tables.TableStyleGallery>();
        services.AddSingleton<PulseOffice.UI.Controls.Tables.ITableLookOptionsDialog, PulseOffice.UI.Controls.Tables.TableLookOptionsDialog>();
        services.AddSingleton<PulseOffice.UI.Controls.Tables.Insert.ITableInsertPrompt, PulseOffice.UI.Controls.Tables.Insert.TableInsertPrompt>();
        services.AddSingleton<PulseOffice.UI.Controls.Links.ILinkAddresses, PulseOffice.UI.Controls.Links.LinkAddresses>();
        services.AddSingleton<PulseOffice.UI.Controls.Review.IReviewPanelRequests, PulseOffice.UI.Controls.Review.ReviewPanelRequests>();
        services.AddSingleton<PulseOffice.UI.Controls.Links.IHyperlinkPrompt, PulseOffice.UI.Controls.Links.HyperlinkPrompt>();
        services.AddSingleton<PulseOffice.UI.Controls.Links.ILinkFollower, PulseOffice.UI.Controls.Links.LinkFollower>();
        services.AddSingleton<PulseOffice.UI.Controls.Links.ILinkTips, PulseOffice.UI.Controls.Links.LinkTips>();
        services.AddSingleton<PulseOffice.UI.Controls.Review.IMentionQuery, PulseOffice.UI.Controls.Review.MentionQuery>();
        services.AddSingleton<PulseOffice.UI.Controls.Review.IMentionPickers, PulseOffice.UI.Controls.Review.MentionPickers>();
        services.AddSingleton<PulseOffice.UI.Controls.Review.ICommentBalloon>(provider => new PulseOffice.UI.Controls.Review.CommentBalloon(
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            provider.GetService<PulseOffice.UI.Controls.Review.IMentionPickers>(),
            provider.GetService<PulseOffice.UI.Controls.Services.IDialogResultAdmission>(),
            provider.GetRequiredService<PulseOffice.Shell.Navigation.ModuleReviewSource>()));
        services.AddSingleton<PulseOffice.UI.Controls.Review.ICommentInPlace, PulseOffice.UI.Controls.Review.CommentInPlace>();
        services.AddSingleton<PulseOffice.Shell.StylePanels.ModuleStylesSource>();
        services.AddSingleton<PulseOffice.UI.Controls.StylePanels.IStyleRenamePrompt, PulseOffice.UI.Controls.StylePanels.StyleRenamePrompt>();
        services.AddSingleton<PulseOffice.Shell.Navigation.ModuleNavigatorSource>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatEditRounds, PulseOffice.UI.Controls.Formatting.FormatEditRounds>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatPanelRequests, PulseOffice.UI.Controls.Formatting.FormatPanelRequests>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatPanelOpener, PulseOffice.UI.Controls.Formatting.FormatPanelOpener>();
        services.AddSingleton<PulseOffice.Shell.Formatting.ModuleFormatSelection>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatSelection>(provider => provider.GetRequiredService<PulseOffice.Shell.Formatting.ModuleFormatSelection>());
        services.AddSingleton<PulseOffice.Shell.Formatting.IModuleFormatSources>(provider => provider.GetRequiredService<PulseOffice.Shell.Formatting.ModuleFormatSelection>());
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IChartPartFocus>(provider => new PulseOffice.UI.Controls.Formatting.ChartPartFocus(
            provider.GetRequiredService<PulseOffice.UI.Controls.Formatting.IFormatPanelRequests>(),
            inline: provider.GetRequiredService<PulseOffice.UI.Controls.Charts.IInlineChartData>()));
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatSectionProvider>(provider => new PulseOffice.UI.Controls.Formatting.ChartFormatSections(
            provider.GetRequiredService<PulseOffice.Charts.IChartSettingsMapper>(),
            provider.GetRequiredService<PulseOffice.Charts.IChartFamilyCatalog>(),
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            focus: provider.GetRequiredService<PulseOffice.UI.Controls.Formatting.IChartPartFocus>(),
            tiles: provider.GetRequiredService<PulseOffice.UI.Controls.Charts.IChartTypeTiles>()));
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatSectionProvider>(provider => new PulseOffice.UI.Controls.Formatting.ShapeFormatSections(
            provider.GetRequiredService<PulseOffice.UI.Controls.Shapes.IShapeStyling>(),
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Fonts.IFontPickerFactory>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Fills.IFillEditors>(),
            provider.GetService<PulseOffice.UI.Controls.Objects.IRasterImageFiles>()));
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IPictureCropSession, PulseOffice.UI.Controls.Formatting.PictureCropSession>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IPictureTools, PulseOffice.UI.Controls.Formatting.PictureTools>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IScreenColourPicker, PulseOffice.UI.Controls.Formatting.ScreenColourPicker>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatSectionProvider>(provider => new PulseOffice.UI.Controls.Formatting.PictureFormatSections(
            new PulseOffice.UI.Controls.Formatting.PictureFormatServices(
                provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
                provider.GetRequiredService<PulseOffice.UI.Controls.Objects.IBitmapPixels>(),
                provider.GetRequiredService<PulseOffice.UI.Controls.Objects.IRasterRecolor>(),
                provider.GetRequiredService<PulseOffice.UI.Controls.Objects.IColorCorrectionPresets>(),
                provider.GetRequiredService<PulseOffice.UI.Controls.Formatting.IPictureCropSession>(),
                provider.GetRequiredService<PulseOffice.UI.Controls.Formatting.IScreenColourPicker>())));
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatSectionProvider>(provider => new PulseOffice.UI.Controls.Formatting.TableFormatSections(
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()));
        services.AddSingleton<PulseOffice.UI.Controls.Tables.ITableStyleChoices, PulseOffice.UI.Controls.Tables.TableStyleChoices>();
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatSectionProvider>(provider => new PulseOffice.UI.Controls.Formatting.ObjectFormatSections(
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()));
        services.AddSingleton(provider => new PulseOffice.Presentations.UI.ObjectFormatting.DeckFormatSource(
            provider.GetRequiredService<PulseOffice.Presentations.UI.IActiveDeckContext>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Formatting.IFormatEditRounds>(),
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Charts.IInlineChartData>(),
            provider.GetRequiredService<PulseOffice.Text.Rich.ITextCultures>(),
            new PulseOffice.Presentations.UI.ObjectFormatting.DeckTableFormatServices(
                provider.GetRequiredService<PulseOffice.Presentations.UI.IDeckTableCellLayout>(),
                new PulseOffice.Document.Embedding.TableStructure(new PulseOffice.Document.Tables.TableSpans(), new PulseOffice.Document.Tables.ColumnWidths()),
                new PulseOffice.Document.Tables.ColumnWidths(),
                provider.GetRequiredService<PulseOffice.Document.Embedding.ITableRowMeasure>()),
            provider.GetRequiredService<PulseOffice.Presentations.UI.IDeckMediaStarts>()));
        services.AddSingleton(provider => new PulseOffice.Sheets.UI.ObjectFormatting.LedgerFormatSource(
            provider.GetRequiredService<PulseOffice.Sheets.UI.IActiveSheetContext>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Formatting.IFormatEditRounds>(),
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            new PulseOffice.Sheets.UI.ShapeText.LedgerShapeFitting(),
            provider.GetRequiredService<PulseOffice.Sheets.UI.ILedgerChartEditSources>()));
        services.AddSingleton(provider => new PulseOffice.Documents.UI.ObjectFormatting.FolioFormatSource(
            provider.GetRequiredService<PulseOffice.Documents.UI.IActiveFolioContext>(),
            new PulseOffice.Documents.UI.ObjectFormatting.FolioFormatServices(
                provider.GetRequiredService<PulseOffice.Documents.UI.Editing.IFolioObjectEditing>(),
                provider.GetRequiredService<PulseOffice.Documents.UI.Commands.IFolioPlacementNames>(),
                provider.GetRequiredService<PulseOffice.UI.Controls.Formatting.IFormatEditRounds>(),
                provider.GetRequiredService<PulseOffice.Documents.UI.Editing.IFolioObjectMover>(),
                provider.GetRequiredService<PulseOffice.UI.Controls.Charts.IInlineChartData>())
            {
                Tables = provider.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioTableEditing>(),
            }));
        services.AddSingleton<PulseOffice.UI.Controls.Formatting.IFormatSectionProvider>(provider => new PulseOffice.Documents.UI.ObjectFormatting.FolioWrapSections(
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()));
        services.AddSingleton<PulseOffice.Shell.Navigation.ModuleReviewSource>();
        services.AddSingleton<PulseOffice.Presentations.UI.DeckNavigatorSource>();
        services.AddSingleton<PulseOffice.Presentations.UI.DeckReviewSource>();
        services.AddSingleton<PulseOffice.Sheets.UI.LedgerNavigatorSource>();
        services.AddSingleton<PulseOffice.UI.Controls.Text.ILanguageChoices, PulseOffice.UI.Controls.Text.LanguageChoices>();
        services.AddSingleton<PulseOffice.UI.Controls.Fields.IMeasureUnits, PulseOffice.UI.Controls.Fields.MeasureUnits>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.ITextFormatPreviews, PulseOffice.UI.Controls.TextFormat.TextFormatPreviews>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.ICharacterSampleLayout, PulseOffice.UI.Controls.TextFormat.CharacterSampleLayout>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IParagraphSampleLayout, PulseOffice.UI.Controls.TextFormat.ParagraphSampleLayout>();
        services.AddSingleton<PulseOffice.UI.Controls.Pages.ILineNumberSampleLayout, PulseOffice.UI.Controls.Pages.LineNumberSampleLayout>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.ICharacterFormatTabs, PulseOffice.UI.Controls.TextFormat.CharacterFormatTabs>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.ICharacterFormatDialog, PulseOffice.UI.Controls.TextFormat.CharacterFormatDialog>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IParagraphFormatTabs, PulseOffice.UI.Controls.TextFormat.ParagraphFormatTabs>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IParagraphFormatDialog, PulseOffice.UI.Controls.TextFormat.ParagraphFormatDialog>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IListLabeler, PulseOffice.UI.Controls.TextFormat.ListLabeler>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IListSampleRows, PulseOffice.UI.Controls.TextFormat.ListSampleRows>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IListPresetCatalog, PulseOffice.UI.Controls.TextFormat.ListPresetCatalog>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IListLevelsEditors, PulseOffice.UI.Controls.TextFormat.ListLevelsEditors>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IListPictureChooser, PulseOffice.UI.Controls.TextFormat.ListPictureChooser>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IListFormatTabs, PulseOffice.UI.Controls.TextFormat.ListFormatTabs>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IListFormatDialog, PulseOffice.UI.Controls.TextFormat.ListFormatDialog>();
        services.AddSingleton<PulseOffice.UI.Controls.TextFormat.IParagraphListFormats, PulseOffice.UI.Controls.TextFormat.ParagraphListFormats>();
        services.AddSingleton<PulseOffice.UI.Controls.Pages.IMarginPresetCatalog, PulseOffice.UI.Controls.Pages.MarginPresetCatalog>();
        services.AddSingleton<PulseOffice.UI.Controls.Pages.IPageMarginsEditors, PulseOffice.UI.Controls.Pages.PageMarginsEditors>();
        services.AddSingleton<PulseOffice.UI.Controls.Pages.IColumnLayoutEditors, PulseOffice.UI.Controls.Pages.ColumnLayoutEditors>();
        services.AddSingleton<PulseOffice.UI.Controls.ISymbolRecents, PulseOffice.UI.Controls.SymbolRecents>();
        services.AddSingleton<PulseOffice.UI.Controls.Pages.IPageNumberPositionGalleries, PulseOffice.UI.Controls.Pages.PageNumberPositionGalleries>();
        services.AddSingleton<PulseOffice.UI.Controls.References.IDialogCollapse>(s => s.GetRequiredService<PulseOffice.Shell.FocusedDialogs>());
        services.AddSingleton<PulseOffice.UI.Controls.References.IReferencePickers, PulseOffice.UI.Controls.References.ReferencePickers>();

        return services;
    }
}
