using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Infrastructure.Services.Notifications;

[Authorize]
public sealed class NotificationHub : Hub { }
