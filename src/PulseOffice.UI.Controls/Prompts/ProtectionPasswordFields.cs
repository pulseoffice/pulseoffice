using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Prompts;

public interface IProtectionPasswordFields
{
    IReadOnlyList<FormField> For(bool lifting);
}

public sealed class ProtectionPasswordFields(ITextCatalog texts) : IProtectionPasswordFields
{
    public const string Password = "password";

    public const string Confirmation = "confirm";

    public IReadOnlyList<FormField> For(bool lifting) => lifting
        ? [new TextField(Password, texts["protect.password.current"]) { Secret = true }]
        :
        [
            new TextField(Password, texts["protect.password"]) { Secret = true },
            new TextField(Confirmation, texts["protect.confirm"])
            {
                Secret = true,
                Problem = values => Equals(values.GetValueOrDefault(Password) as string ?? string.Empty, values.GetValueOrDefault(Confirmation) as string ?? string.Empty)
                    ? null
                    : texts["protect.mismatch"],
            },
        ];
}
