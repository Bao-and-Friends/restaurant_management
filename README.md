# Nhau_management

Ứng dụng quản lý nhà hàng gồm WPF (`RestaurantModern`), ASP.NET Core Web API
(`RestaurantAPI`) và thư viện model/DTO dùng chung (`RestaurantShared`).

## SQL Server

Chọn đúng database trong SQL Server trước khi chạy các file ở [database/scripts](database/scripts).
Với database trống, chạy `Create_Table.sql` rồi chạy `Insert_Data.sql` nếu cần dữ liệu demo.

| File | Mặc định | Chế độ khác ở dòng `DECLARE @Mode` |
| --- | --- | --- |
| `Create_Table.sql` | `CREATE` tạo bảng, khóa, index, sequence và cấu hình VAT | `VERIFY` chỉ kiểm tra. `MIGRATE` nâng cấp database cũ sau khi sao lưu. |
| `Insert_Data.sql` | `DEMO` nạp dữ liệu mẫu vào các bảng trống | `MENU` thêm món còn thiếu trong nhóm M008–M029 theo tên. `RECIPES` bổ sung kho và định lượng mẫu cho thực đơn chuẩn, tách một thùng Tiger khi tạo mã lon. |
| `Drop_All_Tables.sql` | Dừng nếu chưa điền đúng tên database vào `@ConfirmDatabase` | **Xóa dữ liệu, bảng và sequence của ứng dụng**, kể cả bảng phiên cũ. Chỉ dùng khi chủ động làm lại từ đầu. |

Nếu database đang dùng đã cập nhật, không cần chạy lại script nào.
Để đặt mật khẩu riêng cho tài khoản demo, truyền hash BCrypt qua `SESSION_CONTEXT(N'DemoPasswordHash')` trong cùng kết nối trước khi chạy `DEMO`.

## Đơn mang về

Trong **Quản lý bàn → Mang về**, tạo đơn với thông tin nhận món tùy chọn. Đơn dùng hóa đơn có `BanID` trống.
Bảng `DON_MANGVE` lưu thông tin nhận món và trạng thái giao riêng với trạng thái thanh toán.
Với database đã có dữ liệu nhưng thiếu bảng này, dùng chế độ `MIGRATE` của `Create_Table.sql` sau khi sao lưu, rồi kiểm tra bằng `VERIFY`. Không cần nạp lại dữ liệu mẫu.

- Tạo đơn trừ kho ngay. Hủy đơn chưa thanh toán hoàn kho theo lượng thực tế đã trừ.
- Quản lý hoặc thu ngân có thể thu tiền trước hoặc sau khi báo sẵn sàng. Chỉ giao đơn đã thu tiền và sẵn sàng.
- Mã tặng món trừ vào món đã gọi trước. Phần tặng thêm mới trừ kho khi thanh toán. VAT tính sau ưu đãi và bao gồm phí đóng gói nếu có.
- Lịch sử hôm nay tính theo giờ Việt Nam. Đơn còn chờ giao được giữ lại khi qua ngày.
