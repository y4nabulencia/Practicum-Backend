using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;

namespace LicenseApi.Services
{
    public partial class LicenseService
    {
        public async Task<List<AuditLog>> GetFilteredAuditLogsAsync(
            DateTime? startDate, DateTime? endDate, string? actionFilter, 
            string? performerFilter, string? targetFilter, int page, int pageSize)
        {
            return await _auditLog.GetFilteredAuditLogsAsync(
                startDate, endDate, actionFilter, performerFilter, targetFilter, page, pageSize);
        }

        public async Task<int> GetAuditLogCountAsync(
            DateTime? startDate, DateTime? endDate, string? actionFilter,
            string? performerFilter, string? targetFilter)
        {
            return await _auditLog.GetAuditLogCountAsync(
                startDate, endDate, actionFilter, performerFilter, targetFilter);
        }

        public string GenerateAuditCSV(List<AuditLog> logs)
        {
            return _auditLog.GenerateCSV(logs);
        }
    }
}
