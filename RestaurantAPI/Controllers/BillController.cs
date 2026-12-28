using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class BillController(
        IBillService billService,
        IStaffRepository staffRepo,
        IActivityLogRepository activityLog) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var bills = await billService.GetAllBillsAsync();
            return Ok(bills);
        }

        [HttpGet("{hoaDonId:int}")]
        public async Task<IActionResult> GetById(int hoaDonId)
        {
            var result = await billService.GetBillWithDetailsByIdAsync(hoaDonId);
            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Lấy chi tiết hóa đơn thành công!", data.Bill, data.Items)),
                errors => this.Problem(errors)
            );
        }

        [HttpGet("by-table/{banId:int}")]
        public async Task<IActionResult> GetActiveBillByTable(int banId)
        {
            var result = await billService.GetActiveBillByTableAsync(banId);
            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Lấy hóa đơn bàn thành công!", data.Bill, data.Items)),
                errors => this.Problem(errors)
            );
        }

        // Gọi thêm món vào hóa đơn theo HoaDonID (tách biệt với thao tác bàn ở TableController)
        [HttpPost("{hoaDonId:int}/items")]
        public async Task<IActionResult> AddOrderItems(int hoaDonId, [FromBody] AddOrderItemsRequest request)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await billService.AddOrderItemsAsync(hoaDonId, staffIdResult.Value, request.Items);
            if (!result.IsError)
            {
                var bill = result.Value.Bill;
                string target = bill.BanID > 0 ? (bill.TenBan ?? $"Bàn {bill.BanID}") : "Mang về";
                await activityLog.WriteAsync(staffIdResult.Value, "Gọi món", "Gọi thêm món", $"{bill.MaHoaDon} ({target}) · +{request.Items.Sum(x => x.SoLuong)} phần");
            }

            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Gọi món thành công!", data.Bill, data.Items)),
                errors => this.Problem(errors)
            );
        }

        [HttpPut("{hoaDonId:int}/items/quantities")]
        public async Task<IActionResult> UpdateQuantities(int hoaDonId, [FromBody] List<OrderQuantityChange> changes)
        {
            var staff = await this.ResolveStaffIdAsync(staffRepo);
            if (staff.IsError) return this.Problem(staff.Errors);

            var result = await billService.UpdateOrderQuantitiesAsync(hoaDonId, staff.Value, changes);
            if (!result.IsError)
            {
                var bill = result.Value.Bill;
                await activityLog.WriteAsync(staff.Value, "Gọi món", "Cập nhật số lượng món", $"{bill.MaHoaDon} · {changes.Count} dòng");
            }

            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Đã cập nhật số lượng.", data.Bill, data.Items)),
                errors => this.Problem(errors));
        }

        [HttpPut("items/{chiTietId:int}")]
        public async Task<IActionResult> UpdateOrderItem(int chiTietId, [FromBody] UpdateOrderItemRequest request)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await billService.UpdateOrderItemAsync(chiTietId, staffIdResult.Value, request);
            if (!result.IsError)
            {
                var bill = result.Value.Bill;
                await activityLog.WriteAsync(staffIdResult.Value, "Gọi món", "Điều chỉnh món gọi", $"{bill.MaHoaDon} · ChiTietID={chiTietId}, SL={request.SoLuong}");
            }

            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Cập nhật món thành công!", data.Bill, data.Items)),
                errors => this.Problem(errors)
            );
        }

        [HttpDelete("items/{chiTietId:int}")]
        public async Task<IActionResult> RemoveOrderItem(int chiTietId, [FromQuery] string? lyDo = null)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await billService.RemoveOrderItemAsync(chiTietId, staffIdResult.Value, lyDo);
            if (!result.IsError)
            {
                var bill = result.Value.Bill;
                await activityLog.WriteAsync(staffIdResult.Value, "Gọi món", "Xóa món khỏi hóa đơn", $"{bill.MaHoaDon} · ChiTietID={chiTietId}");
            }

            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Xóa món thành công!", data.Bill, data.Items)),
                errors => this.Problem(errors)
            );
        }

        [Authorize(Roles = "Quản lý,Thu ngân")]
        [HttpPost("{hoaDonId:int}/checkout")]
        public async Task<IActionResult> Checkout(int hoaDonId, [FromBody] CheckoutRequest request)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await billService.CheckoutAsync(hoaDonId, staffIdResult.Value, request);
            return result.Match(
                Ok,
                errors => this.Problem(errors)
            );
        }

        [HttpGet("{hoaDonId:int}/history")]
        public async Task<IActionResult> History(int hoaDonId) => Ok(await billService.GetHistoryAsync(hoaDonId));

        [Authorize(Roles = "Thu ngân")]
        [HttpGet("notifications")]
        public async Task<IActionResult> Notifications()
        {
            var staff = await this.ResolveStaffIdAsync(staffRepo);
            if (staff.IsError) return this.Problem(staff.Errors);
            return Ok(await billService.GetNotificationsAsync(staff.Value));
        }

        [Authorize(Roles = "Thu ngân")]
        [HttpPut("notifications/{id:int}/read")]
        public async Task<IActionResult> MarkRead(int id)
        {
            var staff = await this.ResolveStaffIdAsync(staffRepo);
            if (staff.IsError) return this.Problem(staff.Errors);
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();
            return await billService.MarkReadAsync(staff.Value, id, userId)
                ? Ok(new ApiResponse(true, "Đã đọc."))
                : NotFound(new ApiResponse(false, "Không tìm thấy thông báo."));
        }

        [HttpGet("takeaways")]
        public async Task<IActionResult> Takeaways() => Ok(await billService.GetTakeawaysAsync());

        [HttpPost("takeaways")]
        public async Task<IActionResult> CreateTakeaway([FromBody] CreateTakeawayRequest request)
        {
            var staff = await this.ResolveStaffIdAsync(staffRepo);
            if (staff.IsError) return this.Problem(staff.Errors);
            var result = await billService.CreateTakeawayAsync(staff.Value, request);
            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Đã tạo đơn mang về.", data.Bill, data.Items)),
                errors => this.Problem(errors));
        }

        [HttpPut("takeaways/{hoaDonId:int}/{actionName}")]
        public async Task<IActionResult> ChangeTakeaway(int hoaDonId, string actionName)
        {
            var staff = await this.ResolveStaffIdAsync(staffRepo);
            if (staff.IsError) return this.Problem(staff.Errors);
            var result = await billService.ChangeTakeawayAsync(hoaDonId, staff.Value, actionName);
            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Đã cập nhật đơn mang về.", data.Bill, data.Items)),
                errors => this.Problem(errors));
        }

    }
}
