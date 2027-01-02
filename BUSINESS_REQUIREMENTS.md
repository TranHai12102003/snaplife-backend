# 📸 SNAPLIFE - ĐẶC TẢ NGHIỆP VỤ & TẦM NHÌN SẢN PHẨM

> **SnapLife** là ứng dụng kết hợp giữa **Mạng xã hội khoảnh khắc thân mật (Intimate Moments - phong cách Locket)** và **Quản lý chi tiêu thị giác cá nhân (Visual Personal Expense Tracking)**.
>
> Thay vì ghi chép chi tiêu khô khan bằng các con số trong sổ tay, SnapLife biến thói quen chụp ảnh đồ ăn, cà phê, địa điểm check-in hàng ngày thành nhật ký tài chính cá nhân trực quan và không gian trò chuyện gắn kết cùng những người bạn thân thiết.

---

## 🧭 1. Tầm nhìn & Triết lý Cốt lõi của Sản phẩm

1. **Thân mật & Đích thực (Intimate & Real)**:
   - Không có feed công khai tràn ngập người lạ hay nội dung câu tương tác.
   - **Chỉ những ai là Bạn bè (`IsFriend = true`)** mới nhìn thấy khoảnh khắc của nhau.
2. **Thói quen quen thuộc (Behavior-First)**:
   - Trước khi ăn hay khi ghé một quán đẹp, người trẻ luôn có thói quen **"chụp ảnh check-in"**. SnapLife tận dụng chính hành vi này để tự động số hóa chi tiêu cá nhân kèm tên địa điểm.
3. **Kín đáo tài chính cá nhân (Private-by-Default Finance)**:
   - Bạn bè cùng chia sẻ bức ảnh món ăn và tên địa điểm check-in vui vẻ, nhưng con số chi tiêu và hạn mức ngân sách tháng luôn là dữ liệu riêng tư chỉ chính chủ mới nhìn thấy.

---

## 🏛️ 2. Sơ đồ Cấu trúc Nghiệp vụ Cốt lõi

```
                                  SNAPLIFE PLATFORM
                                         │
        ┌────────────────────────────────┼────────────────────────────────┐
        ▼                                ▼                                ▼
┌──────────────────────┐      ┌──────────────────────┐      ┌──────────────────────┐
│  1. LOCKET MOMENTS   │      │ 2. VISUAL EXPENSE    │      │ 3. FRIENDS & PRIVACY │
│ (Khoảnh khắc bạn bè) │      │ (Chi tiêu qua ảnh)   │      │ (Bạn bè & Cài đặt)   │
├──────────────────────┤      ├──────────────────────┤      ├──────────────────────┤
│ • Chụp ảnh + Caption │      │ • Gắn tiền vào món ăn│      │ • Tab Bạn bè 1 chạm  │
│ • Check-in địa điểm  │      │ • Danh mục chi tiêu  │      │ • Tài khoản riêng tư │
│ • Thả Reaction nhanh │      │ • Ngân sách tháng    │      │ • Danh sách đã chặn  │
│ • Chat/Reply từ ảnh  │      │ • Food Calendar      │      │ • Bảo mật tài khoản  │
└──────────────────────┘      └──────────────────────┘      └──────────────────────┘
        ▲                                                                 ▲
        └───────────────────────────────┬─────────────────────────────────┘
                                        ▼
                             ┌──────────────────────┐
                             │ 4. DIRECT 1-1 CHAT   │
                             ├──────────────────────┤
                             │ • Chat 1-1 từ ảnh    │
                             │ • Realtime SignalR   │
                             │ • Banner trong app   │
                             └──────────────────────┘
```

---

## 📋 3. Chi tiết Nghiệp vụ Từng Phân hệ

### 🌟 Phân hệ 1: Khoảnh khắc Bạn bè (Locket-Style Moments)
* **Ý nghĩa**: Chia sẻ nhanh những gì đang diễn ra trong cuộc sống hàng ngày (đang ăn gì, ở đâu, đi với ai).
* **Quy tắc riêng tư (Privacy Rules)**:
  - Mặc định là **Chỉ bạn bè (`Friends`)**.
  - Người dùng có thể chọn phạm vi chia sẻ:
    1. **Tất cả bạn bè (`Friends`)**: Xuất hiện trên bảng tin của toàn bộ danh sách bạn bè.
    2. **Bạn bè cụ thể (`SpecificFriends`)**: Chỉ những người bạn được chọn trong `PostRecipients` mới xem được.
    3. **Riêng tư (`Private`)**: Dùng làm nhật ký cá nhân chỉ mình tôi thấy.
* **Tương tác trên ảnh (Reactions & Direct Feedback)**:
  - Bạn bè có thể thả biểu cảm tức thì (hỗ trợ bộ emoji đầy đủ).
  - **Phản hồi bằng tin nhắn (Instant Reply)**: Nhập câu trả lời trực tiếp bên dưới bức ảnh ➡️ Hệ thống tự động chuyển thành tin nhắn trong cuộc trò chuyện 1-1, đính kèm snapshot bài Snap để mở đầu cuộc đối thoại.

---

### 💰 Phân hệ 2: Quản lý Chi tiêu Thị giác Cá nhân (Visual Personal Expense)
* **Ý nghĩa**: *"Chụp món gì - Ghi tiền món đó"*. Quản lý tài chính cá nhân thông qua hình ảnh thực tế.
* **Quy trình ghi nhận**:
  - Khi chụp ảnh một món ăn/cốc nước/hóa đơn, bật toggle **"Ghi nhận chi tiêu"**:
    - **Số tiền (`Amount`)** & **Tiền tệ (`Currency`, mặc định `VND`)**.
    - **Tên món / Nội dung (`FoodName`)** & **Danh mục (`ExpenseCategory`)**: Ăn sáng, Ăn trưa, Ăn tối, Cà phê, Đi chợ, Di chuyển, Mua sắm hoặc danh mục tự tạo.
    - **Bảo mật số tiền**: Số tiền chi tiêu luôn được ẩn hoàn toàn khỏi bạn bè (`ShowAmountToFriends = false`), chỉ chủ bài viết mới thấy.
* **Báo cáo, Food Calendar & Ngân sách tháng**:
  - **Thống kê Hôm nay / Tuần này / Tháng này**: Biểu đồ phân bổ chi tiêu theo danh mục và xu hướng thời gian.
  - **Hạn mức ngân sách tháng (`MonthlyExpenseBudget`)**: Đặt mục tiêu chi tiêu hàng tháng trong Cài đặt để theo dõi thanh tiến độ và nhận cảnh báo màu trực quan khi sắp chạm (`80–99%`) hoặc vượt ngân sách (`≥100%`).
  - **Food Calendar**: Lịch trực quan hiển thị thumbnail món ăn từng ngày kèm tổng tiền chi tiêu trong ngày đó.

---

### 👥 Phân hệ 3: Bạn bè, Quyền riêng tư & Cài đặt Người dùng (Friends & User Settings)
* **Tab Bạn bè (`FriendsTab`)**: Không gian quản lý danh sách bạn bè, tìm kiếm theo tên/`@username` và duyệt lời mời kết bạn ngay trên thanh điều hướng 5 tab (`Bảng tin · Bạn bè · [Snap] · Chi tiêu · Tin nhắn`).
* **Cài đặt & Bảo mật Tài khoản (Hybrid User Settings)**:
  - **Bảo mật**: Đổi mật khẩu (tự động thu hồi phiên trên các thiết bị khác và giữ phiên máy hiện tại), Đăng xuất khỏi tất cả thiết bị, Vô hiệu hóa tài khoản (`IsActive = false`).
  - **Quyền riêng tư**: Chế độ *Tài khoản riêng tư (`IsPrivate`)* (ẩn khỏi tìm kiếm mờ, người lạ chỉ tìm thấy khi nhập đúng `@username`) và quản lý *Danh sách đã chặn*.
  - **Cá nhân hóa**: Đặt hạn mức ngân sách chi tiêu tháng, bật/tắt banner thông báo tin nhắn trong ứng dụng.

---

### 💬 Phân hệ 4: Trò chuyện 1-1 Realtime (Direct Chat — SignalR)
* Phản hồi trực tiếp từ ảnh Snap vào phòng chat 1-1 giữa hai người bạn.
* Hỗ trợ gửi văn bản, hình ảnh, thu hồi tin nhắn, trạng thái đã xem và banner thông báo tin nhắn mới ngay trong ứng dụng.

---

## 🗄️ 4. Thiết kế Mô hình Dữ liệu Nghiệp vụ Chính

### 1. Bảng `Posts` & `PostRecipients` (Khoảnh khắc, Check-in & Chi tiêu)
- `Id`, `UserId`, `Content`, `Privacy` (`Public`, `Friends`, `Private`, `SpecificFriends`), `IsPinned`.
- **Trường check-in địa điểm**: `LocationName`, `Latitude`, `Longitude`.
- **Trường chi tiêu tích hợp**: `IsExpense`, `Amount`, `Currency`, `ExpenseCategoryId`, `FoodName`, `ShowAmountToFriends`.

### 2. Bảng `ExpenseCategories` (Danh mục Chi tiêu)
- `Id`, `Name`, `Icon`, `Color`, `IsDefault`, `UserId` (`NULL` với danh mục hệ thống).

### 3. Bảng `UserSettings` (Cài đặt Người dùng Đồng bộ)
- `Id`, `UserId` (1-1 với `AspNetUsers`), `MonthlyExpenseBudget` (`decimal(18,2)?`).

### 4. Bảng `Conversations`, `ConversationParticipants` & `Messages` (Trò chuyện 1-1)
- **`Conversations`**: `Id`, `Type` (`Direct`), `DirectKey`, `LastMessageId`, `LastMessagePreview`, `LastMessageAt`, `LastSenderId`.
- **`ConversationParticipants`**: `ConversationId`, `UserId`, `LastReadMessageId`.
- **`Messages`**: `Id`, `ConversationId`, `SenderId`, `MessageType`, `Content`, `RepliedPostId`, `FileId`, `IsRecalled`.

---

## 🎯 5. Bản đồ Lộ trình Phát triển (Module Implementation Roadmap)

```
[Module 1] Identity, Binary Permissions & Account Security (Hoàn thành ✅)
    │
[Module 2] Media & Cloudinary Storage (Hoàn thành ✅)
    │
[Module 3] Profile, Privacy, User Settings & Friends Tab (Hoàn thành ✅)
    │
[Module 4] Snap Moments & Friends-Only Feed (Cốt lõi Locket) (Hoàn thành ✅)
    │
[Module 5] Personal Visual Expense Tracker & Monthly Budget (Hoàn thành ✅)
    │
[Module 6] Direct 1-1 Realtime Chat (SignalR) (Hoàn thành ✅)
```

---
*Tài liệu này là kim chỉ nam nghiệp vụ chính thức cho toàn bộ mã nguồn và quy trình phát triển SnapLife.*
