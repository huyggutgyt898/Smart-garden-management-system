using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SmartFarm.Core.Interfaces;

/// <summary>
/// Hợp đồng chung cho repository: nơi DUY NHẤT nói chuyện với database cho một loại dữ liệu T.
/// Interface chỉ mô tả "làm được việc gì", KHÔNG chứa SQL, Npgsql hay cách lưu trữ cụ thể.
/// Class repository cụ thể (Data/Repositories) mới viết SQL để hiện thực các hàm này.
/// </summary>
/// <typeparam name="T">Kiểu model mà repository quản lý (ví dụ Garden, Plant).</typeparam>
public interface IRepository<T> where T : class
{
    /// <summary>Lấy một bản ghi theo khóa chính. Trả về null nếu không tồn tại.</summary>
    Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Lấy toàn bộ bản ghi. Danh sách rỗng nếu chưa có dữ liệu.</summary>
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Thêm bản ghi mới. Trả về khóa chính do database sinh ra (cột identity).</summary>
    Task<int> AddAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>Cập nhật bản ghi. Trả về true nếu có đúng một dòng được cập nhật.</summary>
    Task<bool> UpdateAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>Xóa bản ghi theo khóa chính. Trả về true nếu có đúng một dòng bị xóa.</summary>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}