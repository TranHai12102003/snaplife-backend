using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SL.Domain.Common.Constants;
using SL.Domain.Engine;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.Security;

namespace SL.WebApi.Hubs
{
    [Authorize]
    public sealed class ChatHub : Hub
    {
        public static class ClientEvents
        {
            public const string ReceiveMessage = "ReceiveMessage";
            public const string MessagesRead = "MessagesRead";
            public const string MessageRecalled = "MessageRecalled";
            public const string UserTyping = "UserTyping";
            public const string PostReactionUpdated = "PostReactionUpdated";
        }

        private readonly IBinaryPermissionRuntimeResolver _permissionResolver;
        private readonly IPermissionMaskEngine _maskEngine;
        private readonly IChatRepository _chatRepository;
        private readonly IRelationshipRepository _relationshipRepository;
        private readonly IChatPresenceTracker _presenceTracker;

        public ChatHub(
            IBinaryPermissionRuntimeResolver permissionResolver,
            IPermissionMaskEngine maskEngine,
            IChatRepository chatRepository,
            IRelationshipRepository relationshipRepository,
            IChatPresenceTracker presenceTracker)
        {
            _permissionResolver = permissionResolver;
            _maskEngine = maskEngine;
            _chatRepository = chatRepository;
            _relationshipRepository = relationshipRepository;
            _presenceTracker = presenceTracker;
        }

        public override async Task OnConnectedAsync()
        {
            var principal = Context.User;
            if (principal?.Identity?.IsAuthenticated != true)
            {
                Context.Abort();
                return;
            }

            var userId = ResolveUserId(principal);
            if (string.IsNullOrWhiteSpace(userId))
            {
                Context.Abort();
                return;
            }

            var securityState = await _permissionResolver.ValidateTokenSecurityStateAsync(principal, Context.ConnectionAborted);
            if (!securityState.IsValid)
            {
                Context.Abort();
                return;
            }

            if (!await HasRealtimeViewPermissionAsync(principal, userId, Context.ConnectionAborted))
            {
                Context.Abort();
                return;
            }

            _presenceTracker.AddConnection(userId, Context.ConnectionId);
            await base.OnConnectedAsync();
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = ResolveUserId(Context.User);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                _presenceTracker.RemoveConnection(userId, Context.ConnectionId);
            }

            return base.OnDisconnectedAsync(exception);
        }

        public async Task SendTyping(long conversationId, bool isTyping)
        {
            var userId = ResolveUserId(Context.User);
            if (string.IsNullOrWhiteSpace(userId) || conversationId <= 0)
            {
                return;
            }

            var conversation = await _chatRepository.GetConversationByIdAsync(conversationId, includeParticipants: true);
            if (conversation == null || !conversation.Participants.Any(p => p.UserId == userId))
            {
                return;
            }

            var otherUserIds = conversation.Participants
                .Where(p => p.UserId != userId)
                .Select(p => p.UserId)
                .ToList();

            if (conversation.Type == ConversationType.Direct && otherUserIds.Count == 1)
            {
                var otherId = otherUserIds[0];
                if (await _relationshipRepository.IsBlockedAsync(userId, otherId) ||
                    !await _relationshipRepository.IsFriendAsync(userId, otherId))
                {
                    return;
                }
            }

            if (otherUserIds.Count > 0)
            {
                await Clients.Users(otherUserIds).SendAsync(
                    ClientEvents.UserTyping,
                    new
                    {
                        ConversationId = conversationId,
                        UserId = userId,
                        IsTyping = isTyping
                    });
            }
        }

        private async Task<bool> HasRealtimeViewPermissionAsync(
            ClaimsPrincipal principal,
            string userId,
            CancellationToken ct)
        {
            var bpClaim = principal.FindFirstValue(PermissionConstants.JwtClaimTypes.BinaryPermissions);
            BinaryPermissionClaimPayload? payload = null;

            if (!string.IsNullOrWhiteSpace(bpClaim) &&
                BinaryPermissionClaimSerializer.TryDeserialize(bpClaim, out var parsed) &&
                parsed != null &&
                !parsed.IsCacheBacked)
            {
                payload = parsed;
            }
            else
            {
                payload = await _permissionResolver.ResolveCacheBackedPermissionsAsync(userId, ct);
            }

            if (payload == null)
            {
                return false;
            }

            return HasFunctionViewPermission(payload, PermissionConstants.Functions.Chat)
                || HasFunctionViewPermission(payload, PermissionConstants.Functions.Posts);
        }

        private bool HasFunctionViewPermission(BinaryPermissionClaimPayload payload, string functionCode)
        {
            var userDirectMask = payload.Direct.TryGetValue(functionCode, out var dm) ? dm : 0L;
            var roleMasks = payload.Roles.Values
                .Select(fnMap => fnMap.TryGetValue(functionCode, out var rm) ? rm : 0L);

            var effectiveMask = _maskEngine.CombineGrantOnly(roleMasks, userDirectMask);
            return _maskEngine.HasPermission(effectiveMask, (long)ActionType.View);
        }

        private static string? ResolveUserId(ClaimsPrincipal? principal)
        {
            return principal?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal?.FindFirstValue(PermissionConstants.JwtClaimTypes.UserId)
                ?? principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        }
    }
}
