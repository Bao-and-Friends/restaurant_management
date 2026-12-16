namespace RestaurantModern.ViewModels.Common;

// Command chỉ đọc khi gửi form. ViewModel không giữ bản sao mật khẩu sau mỗi lần gõ.
public interface IPasswordInput
{
    string ReadPassword();
    void Clear();
}

public sealed record PasswordChangeInputs(
    IPasswordInput NewPassword,
    IPasswordInput Confirmation,
    IPasswordInput? CurrentPassword = null)
{
    public void Clear()
    {
        CurrentPassword?.Clear();
        NewPassword.Clear();
        Confirmation.Clear();
    }
}
