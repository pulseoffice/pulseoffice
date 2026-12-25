using PulseOffice.Localization;

namespace PulseOffice.Presentations.UI;

public interface INewMasters
{
    SlideMaster Create(Theme theme, SlideSize size);
}

public sealed class NewMasters(IMasterFactory masters, IMasterDirection direction, ITextCatalog texts) : INewMasters
{
    public SlideMaster Create(Theme theme, SlideSize size)
    {
        var master = masters.CreateStandard(theme, size);
        return texts.IsRightToLeft ? direction.RightToLeft(master, size) : master;
    }
}
