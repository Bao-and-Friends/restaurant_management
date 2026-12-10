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
    public class ChatController(IChatService chatService, IStaffRepository staffRepo) : ControllerBase
    {
        [HttpGet("contacts")]
        public async Task<IActionResult> GetContacts()
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var contacts = await chatService.GetContactsAsync(staffIdResult.Value);
            return Ok(contacts);
        }

        [HttpGet("messages/{peerStaffId:int}")]
        public async Task<IActionResult> GetMessages(int peerStaffId)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await chatService.GetConversationAsync(staffIdResult.Value, peerStaffId);
            return result.Match(
                Ok,
                errors => this.Problem(errors)
            );
        }

        [HttpPost("send")]
        public async Task<IActionResult> Send([FromBody] SendChatMessageRequest request)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await chatService.SendMessageAsync(staffIdResult.Value, request);
            return result.Match(
                msg => Ok(new SendChatMessageResponse(true, "Gửi tin nhắn thành công!", msg)),
                errors => this.Problem(errors)
            );
        }
    }
}
