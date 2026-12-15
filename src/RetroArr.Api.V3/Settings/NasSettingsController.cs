using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc;
using RetroArr.Core.Configuration;

namespace RetroArr.Api.V3.Settings
{
    /// <summary>The NAS edition's settings page: the environment variables RetroArr reads, set here instead of in compose.</summary>
    [ApiController]
    [Route("api/v3/settings/nas")]
    [SuppressMessage("Microsoft.Design", "CA1062:ValidateArgumentsOfPublicMethods")]
    public class NasSettingsController : ControllerBase
    {
        private readonly NasSettingsService _settings;

        public NasSettingsController(NasSettingsService settings) => _settings = settings;

        [HttpGet]
        public ActionResult<List<NasSettingValue>> Get() => Ok(_settings.Get());

        [HttpPost]
        public ActionResult<List<NasSettingValue>> Save([FromBody] Dictionary<string, string?> values)
        {
            if (values == null) return BadRequest(new { message = "body required" });
            try { return Ok(_settings.Save(values)); }
            catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        }

        public sealed class PasswordList
        {
            public string Text { get; set; } = string.Empty;
        }

        [HttpGet("passwords")]
        public ActionResult<PasswordList> GetPasswords() => Ok(new PasswordList { Text = _settings.GetPasswordList() });

        [HttpPost("passwords")]
        public IActionResult SavePasswords([FromBody] PasswordList body)
        {
            _settings.SavePasswordList(body?.Text);
            return Ok(new PasswordList { Text = _settings.GetPasswordList() });
        }
    }
}
