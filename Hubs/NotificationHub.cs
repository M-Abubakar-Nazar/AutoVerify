using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace AutoVerifyMVC.Hubs;

[Authorize(Policy = "AdminMfa")]
public sealed class NotificationHub : Hub
{
}
