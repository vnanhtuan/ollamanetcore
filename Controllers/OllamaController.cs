using Microsoft.AspNetCore.Mvc;
using OllamaSharp;
using System.Text;

namespace ainetcore.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OllamaController : ControllerBase
    {
        private readonly IOllamaApiClient _ollamaClient;

        // Inject IOllamaApiClient đã được đăng ký ở Program.cs vào Controller
        public OllamaController(IOllamaApiClient ollamaClient)
        {
            _ollamaClient = ollamaClient;
        }

        // Định nghĩa class (record) để nhận request body từ client
        // Định nghĩa class (record) để nhận request body từ client
        public record PromptRequest(string Prompt);

        // Class nhận request body (form-data) để Swagger hiển thị nút upload file
        public class ImageUploadRequest
        {
            [FromForm(Name = "image")]
            public IFormFile Image { get; set; }

            [FromForm(Name = "prompt")]
            public string Prompt { get; set; }
        }

        /// <summary>
        /// Endpoint nhận prompt và trả về kết quả từ Ollama
        /// POST: api/ollama/generate
        /// </summary>
        [HttpPost("generate")]
        public async Task<IActionResult> Generate([FromBody] PromptRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                return BadRequest(new { Error = "Prompt không được để trống." });
            }

            try
            {
                var responseBuilder = new StringBuilder();

                // GenerateAsync của OllamaSharp trả về dạng stream (từng chữ một).
                // Ở đây chúng ta hứng toàn bộ stream, ghép lại thành một chuỗi hoàn chỉnh rồi mới trả về cho client.
                await foreach (var streamResult in _ollamaClient.GenerateAsync(request.Prompt))
                {
                    responseBuilder.Append(streamResult.Response);
                }

                // Trả về kết quả JSON
                return Ok(new
                {
                    Model = _ollamaClient.SelectedModel,
                    Result = responseBuilder.ToString()
                });
            }
            catch (HttpRequestException ex)
            {
                // Bắt lỗi nếu phần mềm Ollama ở máy trạm chưa được bật
                return StatusCode(503, new { 
                    Error = "Không thể kết nối tới phần mềm Ollama.", 
                    Suggestion = "Hãy chắc chắn rằng phần mềm Ollama đang chạy trên máy ở port 11434.",
                    Detail = ex.Message 
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "Đã xảy ra lỗi hệ thống", Detail = ex.Message });
            }
        }
    
        [HttpPost("analyze-image")]
        [Consumes("multipart/form-data")]
        public async Task AnalyzeImage([FromForm] ImageUploadRequest request)
        {
            if (request.Image == null || request.Image.Length == 0)
            {
                Response.StatusCode = 400;
                await Response.WriteAsJsonAsync(new { Error = "Vui lòng tải lên một tấm ảnh hợp lệ." });
                return;
            }

            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                Response.StatusCode = 400;
                await Response.WriteAsJsonAsync(new { Error = "Prompt không được để trống." });
                return;
            }

            try
            {
                Response.ContentType = "text/plain; charset=utf-8";

                // Đọc file ảnh và chuyển đổi thành mảng byte (byte array)
                using var memoryStream = new MemoryStream();
                await request.Image.CopyToAsync(memoryStream);
                var imageBytes = memoryStream.ToArray();

                // Tạo đối tượng GenerateRequest để có thể đính kèm nhiều thuộc tính mở rộng (như Images)
                var generateRequest = new OllamaSharp.Models.GenerateRequest
                {
                    Model = _ollamaClient.SelectedModel,
                    Prompt = request.Prompt,
                    // Thêm mảng byte ảnh vào danh sách.
                    // Lưu ý: Nếu phiên bản OllamaSharp cũ yêu cầu kiểu chuỗi Base64, bạn thay bằng: new[] { Convert.ToBase64String(imageBytes) }
                    Images = new[] { Convert.ToBase64String(imageBytes) } 
                };

                // Gọi GenerateAsync với đối tượng cấu hình request vừa tạo
                await foreach (var streamResult in _ollamaClient.GenerateAsync(generateRequest))
                {
                    if (!string.IsNullOrEmpty(streamResult.Response))
                    {
                        await Response.WriteAsync(streamResult.Response);
                        await Response.Body.FlushAsync(); // Bắt buộc phải Flush để đẩy dữ liệu đi ngay
                    }
                }
            }
            catch (HttpRequestException ex)
            {
                Response.StatusCode = 503;
                await Response.WriteAsync($"[Lỗi Hệ Thống]: Không thể kết nối tới Ollama. Chi tiết: {ex.Message}");
            }
            catch (Exception ex)
            {
                Response.StatusCode = 500;
                await Response.WriteAsync($"[Lỗi Hệ Thống]: Đã xảy ra lỗi khi phân tích ảnh. Chi tiết: {ex.Message}");
            }
        }
    }
}