using System.Security.Claims;
using ErrorOr;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Common
{
    public static class ApiControllerExtensions
    {
        public static IActionResult Problem(this ControllerBase controller, List<Error> errors)
        {
            if (errors.Count == 0)
                return controller.Problem();

            var firstError = errors[0];
            var response = new ApiResponse(false, firstError.Description);

            return firstError.Type switch
            {
                ErrorType.NotFound => controller.NotFound(response),
                ErrorType.Unauthorized => controller.Unauthorized(response),
                ErrorType.Forbidden => controller.StatusCode(StatusCodes.Status403Forbidden, response),
                ErrorType.Conflict => controller.Conflict(response),
                ErrorType.Validation => controller.BadRequest(response),
                _ => controller.BadRequest(response)
            };
        }

        // Lấy NhanVienID từ JWT: ưu tiên claim NhanVienID, fallback sang MaNV để tương thích token cũ
        public static async Task<ErrorOr<int>> ResolveStaffIdAsync(this ControllerBase controller, IStaffRepository staffRepo)
        {
            var idClaim = controller.User.FindFirstValue("NhanVienID");
            if (int.TryParse(idClaim, out int nhanVienId) && nhanVienId > 0)
                return nhanVienId;

            var maNV = controller.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrWhiteSpace(maNV))
            {
                var staff = await staffRepo.GetByMaNVAsync(maNV);
                if (staff is not null)
                    return staff.NhanVienID;
            }

            return Error.Unauthorized("Auth.InvalidStaffClaim", "Không xác định được nhân viên từ token đăng nhập!");
        }
    }
}
