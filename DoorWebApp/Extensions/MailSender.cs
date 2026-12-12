using System.Net;
using System.Net.Mail;
using System.Text;

namespace DoorWebApp.Extensions
{
    /// <summary>
    /// 系統寄信（重設密碼、契約審閱通知、簽署驗證碼、契約副本）。
    /// 寄件帳號與密碼讀取設定的 "Mail" 區段（Mail:From、Mail:Password），密碼不寫在程式碼與版本庫中；
    /// 正式機請在部署目錄的 appsettings.json 或環境變數 Mail__Password 設定。
    /// </summary>
    public static class MailSender
    {
        private const string DefaultFromMail = "doormusic2024@gmail.com";

        private static string fromMail = DefaultFromMail;
        private static string? fromPassword;

        /// <summary>啟動時讀取寄信設定。</summary>
        public static void Configure(IConfiguration configuration)
        {
            var section = configuration.GetSection("Mail");
            fromMail = string.IsNullOrWhiteSpace(section["From"]) ? DefaultFromMail : section["From"]!;
            fromPassword = section["Password"];
        }

        public record Attachment(string FileName, byte[] Content, string MediaType = "application/pdf");

        public static void Send(string to, string subject, string htmlBody, params Attachment[] attachments)
        {
            if (string.IsNullOrWhiteSpace(fromPassword))
                throw new InvalidOperationException("未設定寄信密碼（設定 Mail:Password 或環境變數 Mail__Password）");

            using var message = new MailMessage
            {
                From = new MailAddress(fromMail, "樂光音樂教室"),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true,
                BodyEncoding = Encoding.UTF8,
                SubjectEncoding = Encoding.UTF8,
            };
            message.To.Add(new MailAddress(to));

            foreach (var a in attachments)
            {
                var stream = new MemoryStream(a.Content);
                message.Attachments.Add(new System.Net.Mail.Attachment(stream, a.FileName, a.MediaType));
            }

            using var smtpClient = new SmtpClient("smtp.gmail.com")
            {
                Port = 587,
                Credentials = new NetworkCredential(fromMail, fromPassword),
                EnableSsl = true
            };
            smtpClient.Send(message);
        }
    }
}
