using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Enums;
using SL.Domain.IServices;
using SL.Domain.VModels.Chat;
using SL.WebApi.Attributes;

namespace SL.WebApi.Controllers
{
    [Route(Strings.BaseRoute)]
    public class ChatController : ApiControllerBase
    {
        private readonly IChatService _chatService;

        public ChatController(IChatService chatService)
        {
            _chatService = chatService;
        }

        [HttpGet("Conversations")]
        [BinaryAuthorize(PermissionConstants.Functions.Chat, ActionType.View)]
        public async Task<ActionResult<ResponseResult>> GetConversations([FromQuery] ConversationFilterVModel filter)
        {
            var result = await _chatService.GetConversationsAsync(filter);
            return ToResponseActionResult(result);
        }

        [HttpPost("Direct/{targetUserId}")]
        [BinaryAuthorize(PermissionConstants.Functions.Chat, ActionType.Create)]
        public async Task<ActionResult<ResponseResult>> GetOrCreateDirect(string targetUserId)
        {
            var result = await _chatService.GetOrCreateDirectConversationAsync(targetUserId);
            return ToResponseActionResult(result);
        }

        [HttpPost("ReplyPost")]
        [BinaryAuthorize(PermissionConstants.Functions.Chat, ActionType.Create)]
        public async Task<ActionResult<ResponseResult>> ReplyPost([FromBody] ReplyPostRequest request)
        {
            var result = await _chatService.ReplyToPostAsync(request);
            return ToResponseActionResult(result);
        }

        [HttpGet("Conversations/{conversationId:long}/Messages")]
        [BinaryAuthorize(PermissionConstants.Functions.Chat, ActionType.View)]
        public async Task<ActionResult<ResponseResult>> GetMessages(long conversationId, [FromQuery] MessageFilterVModel filter)
        {
            var result = await _chatService.GetMessagesAsync(conversationId, filter);
            return ToResponseActionResult(result);
        }

        [HttpPost("Conversations/{conversationId:long}/Messages")]
        [BinaryAuthorize(PermissionConstants.Functions.Chat, ActionType.Create)]
        public async Task<ActionResult<ResponseResult>> SendMessage(long conversationId, [FromBody] SendMessageRequest request)
        {
            var result = await _chatService.SendMessageAsync(conversationId, request);
            return ToResponseActionResult(result);
        }

        [HttpPut("Conversations/{conversationId:long}/Read")]
        [BinaryAuthorize(PermissionConstants.Functions.Chat, ActionType.View)]
        public async Task<ActionResult<ResponseResult>> MarkAsRead(long conversationId)
        {
            var result = await _chatService.MarkAsReadAsync(conversationId);
            return ToResponseActionResult(result);
        }

        [HttpDelete("Messages/{messageId:long}")]
        [BinaryAuthorize(PermissionConstants.Functions.Chat, ActionType.Delete)]
        public async Task<ActionResult<ResponseResult>> RecallMessage(long messageId)
        {
            var result = await _chatService.RecallMessageAsync(messageId);
            return ToResponseActionResult(result);
        }
    }
}
