namespace SmartFarm.Core.Common;

/// <summary>Phân loại lỗi để giao diện biết nên phản ứng thế nào (focus ô nhập, hiện MessageBox...).</summary>
public enum ResultErrorKind
{
    None = 0,
    Validation,
    InvalidCredentials,
    AccountLocked,
    InvalidRole,
    GreenhouseNotAssigned,
    Unauthorized,
    Configuration,
    DatabaseUnavailable,
    DatabaseError,
    Unexpected
}

/// <summary>
/// Kết quả của một thao tác không trả dữ liệu (ví dụ đổi mật khẩu): thành công hoặc thất bại + thông báo.
/// Dùng <see cref="Result{T}"/> khi thao tác thành công còn phải trả kèm dữ liệu.
/// </summary>
public class Result
{
    protected Result(bool isSuccess, ResultErrorKind errorKind, string message)
    {
        IsSuccess = isSuccess;
        ErrorKind = errorKind;
        Message = message ?? string.Empty;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;

    /// <summary>Loại lỗi. Luôn là <see cref="ResultErrorKind.None"/> khi thành công.</summary>
    public ResultErrorKind ErrorKind { get; }

    /// <summary>Thông báo tiếng Việt an toàn để hiển thị cho người dùng (thành công hoặc thất bại).</summary>
    public string Message { get; }

    /// <summary>Giữ lại cho code cũ: chính là <see cref="Message"/> khi thất bại, rỗng khi thành công.</summary>
    public string Error => IsSuccess ? string.Empty : Message;

    public static Result Success(string message = "") => new(true, ResultErrorKind.None, message);

    public static Result Failure(ResultErrorKind kind, string message) => new(false, kind, message);

    /// <summary>Lỗi nghiệp vụ thông thường (mặc định là <see cref="ResultErrorKind.Validation"/>).</summary>
    public static Result Failure(string message, ResultErrorKind kind = ResultErrorKind.Validation) =>
        new(false, kind, message);
}

/// <summary>
/// Kết quả có kèm dữ liệu kiểu T khi thành công. Ví dụ: Result&lt;User&gt; cho đăng nhập.
/// Thành công: dùng <see cref="Data"/>. Thất bại: <see cref="Data"/> là null, xem <see cref="Message"/>.
/// </summary>
public sealed class Result<T> : Result
{
    private Result(bool isSuccess, T? data, ResultErrorKind errorKind, string message)
        : base(isSuccess, errorKind, message)
    {
        Data = data;
    }

    /// <summary>Dữ liệu trả về. Chỉ có giá trị khi <see cref="Result.IsSuccess"/> là true.</summary>
    public T? Data { get; }

    /// <summary>Giữ lại cho code cũ: cùng giá trị với <see cref="Data"/>.</summary>
    public T? Value => Data;

    public static Result<T> Success(T data, string message = "") =>
        new(true, data, ResultErrorKind.None, message);

    // "new" vì cùng chữ ký với Result.Failure: bản này trả về Result<T> thay vì Result.
    public static new Result<T> Failure(ResultErrorKind kind, string message) =>
        new(false, default, kind, message);

    /// <summary>Lỗi nghiệp vụ thông thường (mặc định là <see cref="ResultErrorKind.Validation"/>).</summary>
    public static new Result<T> Failure(string message, ResultErrorKind kind = ResultErrorKind.Validation) =>
        new(false, default, kind, message);

    // Hai tên cũ, giữ lại để AuthService đang dùng vẫn biên dịch được.
    public static Result<T> Ok(T value) => Success(value);

    public static Result<T> Fail(ResultErrorKind kind, string error) => Failure(kind, error);
}