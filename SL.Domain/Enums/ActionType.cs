namespace SL.Domain.Enums
{
    /// <summary>
    /// Binary permission action flags matching dbo.Actions.Id (bigint power-of-two BitValue).
    /// Create (2) and Delete (8) are intentionally separated for social &amp; expense moderation granularity.
    /// Supports up to 62 positive bit positions (1L &lt;&lt; 0 to 1L &lt;&lt; 61) using signed 64-bit long.
    /// </summary>
    [Flags]
    public enum ActionType : long
    {
        None         = 0,
        View         = 1L << 0, // 1   - Xem
        Create       = 1L << 1, // 2   - Thêm mới
        Edit         = 1L << 2, // 4   - Chỉnh sửa
        Delete       = 1L << 3, // 8   - Xóa
        Activate     = 1L << 4, // 16  - Kích hoạt / Vô hiệu hóa
        AssignRevoke = 1L << 5, // 32  - Gán / Thu hồi quyền
        Approve      = 1L << 6, // 64  - Duyệt / Xác nhận
        ImportExport = 1L << 7, // 128 - Nhập / Xuất dữ liệu
        Lock         = 1L << 8, // 256 - Khóa / Ghim

        All = View
            | Create
            | Edit
            | Delete
            | Activate
            | AssignRevoke
            | Approve
            | ImportExport
            | Lock // 511
    }
}
