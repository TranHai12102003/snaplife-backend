namespace SL.Domain.Enums
{
    /// <summary>
    /// Resource-scoped binary permission flags for Squad/Group members (Module 6).
    /// Evaluated with the same IPermissionMaskEngine as system-level ActionType.
    /// </summary>
    [Flags]
    public enum GroupActionType : long
    {
        None           = 0,
        ViewGroup      = 1L << 0, // 1   - Xem nhóm, Group Feed, công nợ
        PostSnap       = 1L << 1, // 2   - Đăng Snap vào nhóm
        CreateBill     = 1L << 2, // 4   - Tạo hóa đơn chia tiền
        ManageAllBills = 1L << 3, // 8   - Sửa/xóa mọi bill & snap trong nhóm
        InviteMembers  = 1L << 4, // 16  - Mời thành viên / tạo mã mời
        EditGroupInfo  = 1L << 5, // 32  - Sửa tên, ảnh, mô tả nhóm
        RemoveMembers  = 1L << 6, // 64  - Xóa thành viên (Member)
        ManageAdmins   = 1L << 7, // 128 - Bổ nhiệm/hạ quyền Admin
        DeleteGroup    = 1L << 8, // 256 - Giải tán / xóa nhóm
        ManageFund     = 1L << 9, // 512 - Quản lý quỹ chung nhóm

        MemberDefault  = ViewGroup | PostSnap | CreateBill,
        AdminDefault   = MemberDefault | ManageAllBills | InviteMembers | EditGroupInfo | RemoveMembers | ManageFund,
        OwnerDefault   = AdminDefault | ManageAdmins | DeleteGroup
    }
}
