using System;
using System.IO;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using RadzenBlazorTemplate.Models;

namespace RadzenBlazorTemplate.Features.Uploads
{
    public partial class UploadController : Controller
    {
        private readonly IWebHostEnvironment environment;
        private readonly ILogger<UploadController> logger;

        public UploadController(IWebHostEnvironment environment, ILogger<UploadController> logger)
        {
            this.environment = environment;
            this.logger = logger;
        }

        // Single file upload
        [HttpPost("upload/single")]
        public IActionResult Single(IFormFile file)
        {
            try
            {
                // Put your code here
                return StatusCode(200);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Single-file upload failed.");
                return StatusCode(500, Result<object>.FromException(ex));
            }
        }

        // Multiple files upload
        [HttpPost("upload/multiple")]
        public IActionResult Multiple(IFormFile[] files)
        {
            try
            {
                // Put your code here
                return StatusCode(200);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Multiple-file upload failed.");
                return StatusCode(500, Result<object>.FromException(ex));
            }
        }

        // Multiple files upload with parameter
        [HttpPost("upload/{id}")]
        public IActionResult Post(IFormFile[] files, int id)
        {
            try
            {
                // Put your code here
                return StatusCode(200);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Parameterized file upload failed.");
                return StatusCode(500, Result<object>.FromException(ex));
            }
        }

        // Image file upload (used by HtmlEditor components)
        [HttpPost("upload/image")]
        public IActionResult Image(IFormFile file)
        {
            try
            {
                var fileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";

                using (var stream = new FileStream(Path.Combine(environment.WebRootPath, fileName), FileMode.Create))
                {
                    // Save the file
                    file.CopyTo(stream);

                    // Return the URL of the file
                    var url = Url.Content($"~/{fileName}");

                    return Ok(new { Url = url });
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Image upload failed.");
                return StatusCode(500, Result<object>.FromException(ex));
            }
        }
    }
}
