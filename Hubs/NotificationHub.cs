using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;

namespace LicenseApi.Hubs
{
    public class NotificationHub : Hub
    {
        public async Task JoinDepartmentGroup(string departmentName)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, departmentName);
        }

        public async Task JoinUserGroup(string username)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{username.ToLower()}");
        }

        public async Task LeaveDepartmentGroup(string departmentName)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, departmentName);
        }

        public async Task LeaveUserGroup(string username)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user_{username.ToLower()}");
        }

        public async Task BroadcastSystemMessage(string title, string message, string type)
        {
            await Clients.All.SendAsync("ReceiveSystemBroadcast", new { title, message, type });
        }
    }
}
