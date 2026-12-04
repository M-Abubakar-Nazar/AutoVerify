namespace AutoVerifyMVC.Services;

public sealed class SmtpEmailOptions
{
    public const string SectionName = "Email:Smtp";
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "AutoVerify";
    public bool UseSsl { get; set; } = true;
}
