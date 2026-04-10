using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RechargeAPI.Domain.Entities;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;
using System.Net.Mail;

namespace RechargeAPI.Application.Services;

public interface INotificationService
{
    Task SendSMSAsync(string mobile, string message);
    Task SendEmailAsync(string toEmail, string subject, string body);
    Task SendWhatsAppAsync(string mobile, string message);
    Task SendTransactionNotificationAsync(long userId, Transaction txn);
}

public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(AppDbContext db, IHttpClientFactory httpFactory, ILogger<NotificationService> logger)
    {
        _db = db; _httpFactory = httpFactory; _logger = logger;
    }

    public async Task SendSMSAsync(string mobile, string message)
    {
        var smsApi = await _db.SMSAPIs.FirstOrDefaultAsync(s => s.IsDefault && s.IsActive);
        if (smsApi == null) { _logger.LogWarning("No default SMS API configured."); return; }

        try
        {
            var client = _httpFactory.CreateClient();
            // Generic SMS API call - adjust for your provider (Fast2SMS, MSG91, etc.)
            var url = $"{smsApi.APIURL}?key={smsApi.APIKey}&sender={smsApi.SenderId}&to={mobile}&message={Uri.EscapeDataString(message)}";
            await client.GetAsync(url);

            _db.NotificationLogs.Add(new NotificationLog
            {
                NotifType = NotificationType.SMS,
                Recipient = mobile,
                Message = message,
                Status = "SENT"
            });
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SMS send failed to {Mobile}", mobile);
        }
    }

    public async Task SendEmailAsync(string toEmail, string subject, string body)
    {
        var emailApi = await _db.EmailAPIs.FirstOrDefaultAsync(e => e.IsDefault && e.IsActive);
        if (emailApi == null) { _logger.LogWarning("No default Email API configured."); return; }

        try
        {
            using var smtp = new SmtpClient(emailApi.SMTPHost, emailApi.SMTPPort ?? 587)
            {
                EnableSsl = emailApi.IsSSL,
                Credentials = new System.Net.NetworkCredential(emailApi.Username, emailApi.Password)
            };

            var mail = new MailMessage(emailApi.FromEmail!, toEmail, subject, body)
            { IsBodyHtml = true };
            await smtp.SendMailAsync(mail);

            _db.NotificationLogs.Add(new NotificationLog
            {
                NotifType = NotificationType.Email,
                Recipient = toEmail,
                Message = subject,
                Status = "SENT"
            });
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Email send failed to {Email}", toEmail);
        }
    }

    public async Task SendWhatsAppAsync(string mobile, string message)
    {
        var waApi = await _db.WhatsAppAPIs.FirstOrDefaultAsync(w => w.IsDefault && w.IsActive);
        if (waApi == null) { _logger.LogWarning("No default WhatsApp API configured."); return; }

        try
        {
            var client = _httpFactory.CreateClient();
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {waApi.AccessToken}");

            var payload = new
            {
                messaging_product = "whatsapp",
                to = mobile,
                type = "text",
                text = new { body = message }
            };

            var url = $"{waApi.APIURL}/{waApi.PhoneNumberId}/messages";
            await client.PostAsJsonAsync(url, payload);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WhatsApp send failed to {Mobile}", mobile);
        }
    }

    public async Task SendTransactionNotificationAsync(long userId, Transaction txn)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return;

        var status = txn.Status == Domain.Enums.TransactionStatus.Success ? "Successful" : "Failed";
        var msg = $"Recharge {status}! A/C: {txn.AccountNo}, Amt: ₹{txn.Amount}, TxnID: {txn.TransactionUID}";

        if (!string.IsNullOrEmpty(user.MobileNo))
            await SendSMSAsync(user.MobileNo, msg);

        if (!string.IsNullOrEmpty(user.Email))
            await SendEmailAsync(user.Email, $"Recharge {status} - {txn.TransactionUID}", BuildEmailBody(txn, user.FullName));
    }

    private static string BuildEmailBody(Transaction txn, string name) => $"""
        <h2>Dear {name},</h2>
        <p>Your recharge transaction status: <strong>{txn.Status}</strong></p>
        <table border="1" cellpadding="8">
          <tr><td>Transaction ID</td><td>{txn.TransactionUID}</td></tr>
          <tr><td>Account No</td><td>{txn.AccountNo}</td></tr>
          <tr><td>Amount</td><td>₹{txn.Amount}</td></tr>
          <tr><td>Status</td><td>{txn.Status}</td></tr>
          <tr><td>Operator Reference</td><td>{txn.LiveId ?? "N/A"}</td></tr>
          <tr><td>Date/Time</td><td>{txn.CreatedAt:dd-MMM-yyyy HH:mm:ss}</td></tr>
        </table>
        <p>Thank you for using our service!</p>
        """;
}
