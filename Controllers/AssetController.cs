using Microsoft.AspNetCore.Mvc;
using LicenseApi.Models;
using LicenseApi.Services;
using System.Threading.Tasks;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AssetController : ControllerBase
    {
        private readonly AssetService _assetService;

        public AssetController(AssetService assetService)
        {
            _assetService = assetService;
        }

        [HttpGet("list/{departmentId}")]
        public async Task<IActionResult> GetAssets(string departmentId)
        {
            var assets = await _assetService.GetAssetsAsync(departmentId);
            return Ok(assets);
        }

        [HttpGet("inventory/{departmentId}")]
        public async Task<IActionResult> GetInventory(string departmentId)
        {
            var inventory = await _assetService.GetInventoryAsync(departmentId);
            return Ok(inventory);
        }

        [HttpPost("status/{assetId}")]
        public async Task<IActionResult> UpdateStatus(int assetId, [FromBody] string status)
        {
            var success = await _assetService.UpdateAssetStatusAsync(assetId, status);
            if (success) return Ok(new { message = "Asset status updated" });
            return StatusCode(500, "Update failed");
        }

        [HttpPost("inventory/adjust/{itemId}")]
        public async Task<IActionResult> AdjustStock(int itemId, [FromBody] int change)
        {
            var success = await _assetService.UpdateStockLevelAsync(itemId, change);
            if (success) return Ok(new { message = "Stock adjusted" });
            return StatusCode(500, "Update failed");
        }
    }
}
