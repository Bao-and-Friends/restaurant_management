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
