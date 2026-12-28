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
    public class TableController(
        ITableService tableService,
        IBillService billService,
        IStaffRepository staffRepo,
        IActivityLogRepository activityLog) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var tables = await tableService.GetAllTablesAsync();
            return Ok(tables);
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPost("Insert-table")]
        public async Task<IActionResult> InsertTable([FromBody] AddTableRequest request)
        {
            var result = await tableService.InsertTableAsync(request);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Quản lý bàn", "Thêm bàn mới", $"{result.Value.MaBan} · {result.Value.TenBan} ({result.Value.SucChua} chỗ)");
            }

            return result.Match(
                table => Ok(new InsertTablesResponse(true, "Tạo bàn thành công!", [table])),
                errors => this.Problem(errors)
            );
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPost("Insert-tables")]
        public async Task<IActionResult> InsertTables([FromBody] List<AddTableRequest> requests)
        {
            var result = await tableService.InsertTablesAsync(requests);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Quản lý bàn", "Thêm nhiều bàn mới", $"Số lượng: {result.Value.Count}");
            }

            return result.Match(
                tables => Ok(new InsertTablesResponse(true, $"Tạo {tables.Count} bàn thành công!", tables)),
                errors => this.Problem(errors)
            );
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPut("{banId:int}")]
        public async Task<IActionResult> UpdateTable(int banId, [FromBody] UpdateTableRequest request)
        {
            var result = await tableService.UpdateTableAsync(banId, request);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Quản lý bàn", "Cập nhật thông tin bàn", $"{result.Value.MaBan} · {result.Value.TenBan} ({result.Value.SucChua} chỗ)");
            }

            return result.Match(
                table => Ok(new TableActionResponse(true, "Cập nhật thông tin bàn thành công!", table)),
                errors => this.Problem(errors)
            );
        }

        [Authorize(Roles = "Quản lý")]
        [HttpDelete("{banId:int}")]
        public async Task<IActionResult> DeleteTable(int banId)
        {
            var result = await tableService.DeleteTableAsync(banId);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Quản lý bàn", "Xóa bàn ăn", $"BanID={banId}");
            }

            return result.Match(
                _ => Ok(new ApiResponse(true, "Đã xóa bàn ăn thành công!")),
                errors => this.Problem(errors)
            );
        }

        [Authorize(Roles = "Quản lý,Thu ngân,Phục vụ")]
        [HttpPost("{banId:int}/reserve")]
        public async Task<IActionResult> ReserveTable(int banId, [FromBody] ReserveTableRequest request)
        {
            var staffId = await this.ResolveStaffIdAsync(staffRepo);
            if (staffId.IsError) return this.Problem(staffId.Errors);

            var result = await tableService.ReserveTableAsync(banId, staffId.Value, request);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Đặt bàn thành công.")),
                errors => this.Problem(errors));
        }

        // Mở bàn (Trống / Đã Đặt) và khởi tạo hóa đơn trống gắn với bàn
        [HttpPost("{banId:int}/open")]
        public async Task<IActionResult> OpenTable(int banId, [FromBody] OpenTableRequest? request = null)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await billService.OpenTableAsync(banId, staffIdResult.Value, request?.GhiChu);
            return result.Match(
                data => Ok(new BillWithDetailsResponse(true, "Mở bàn và tạo hóa đơn thành công!", data.Bill, data.Items)),
                errors => this.Problem(errors)
            );
        }

        // Hủy mở bàn khi khách chưa gọi món, trả bàn về Trống
        [HttpPost("{banId:int}/cancel")]
        public async Task<IActionResult> CancelOpenTable(int banId, [FromBody] CancelOpenTableRequest? request = null)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await billService.CancelOpenTableAsync(banId, staffIdResult.Value, request?.LyDo);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Hủy mở bàn thành công!")),
                errors => this.Problem(errors)
            );
        }

        // Xác nhận đã dọn xong bàn (Chờ Dọn -> Trống)
        [HttpPost("{banId:int}/finish-cleaning")]
        public async Task<IActionResult> FinishCleaning(int banId)
        {
            var staffId = await this.ResolveStaffIdAsync(staffRepo);
            if (staffId.IsError) return this.Problem(staffId.Errors);
            var result = await billService.FinishCleaningTableAsync(banId, staffId.Value);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Đã xác nhận dọn bàn xong!")),
                errors => this.Problem(errors)
            );
        }
    }
}
