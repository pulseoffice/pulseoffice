using PulseOffice.Localization;

namespace PulseOffice.Shell;

public interface ILockHolderTexts
{
    string Name(ShareClaim holder);

    string OpenedReadOnly(string documentName, ShareClaim holder);
}

public sealed class LockHolderTexts(ITextCatalog texts) : ILockHolderTexts
{
    public string Name(ShareClaim holder)
    {
        ArgumentNullException.ThrowIfNull(holder);
        if (holder.User.Length == 0) return texts["lock.holder.unknown"];
        return holder.Machine.Length == 0 ? holder.User : texts.Format("lock.holder.onMachine", holder.User, holder.Machine);
    }

    public string OpenedReadOnly(string documentName, ShareClaim holder)
    {
        ArgumentNullException.ThrowIfNull(holder);
        return holder.PossiblyOf is { } other
            ? texts.Format("status.open.perhapsHeldByOther", documentName, Name(holder), other)
            : texts.Format("status.open.heldByOther", documentName, Name(holder));
    }
}
