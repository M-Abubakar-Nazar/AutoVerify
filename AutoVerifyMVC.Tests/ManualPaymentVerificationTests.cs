using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class ManualPaymentVerificationTests
{
    [Theory]
    [InlineData("receipt.jpg", new byte[] { 255, 216, 255, 0 })]
    [InlineData("receipt.jpeg", new byte[] { 255, 216, 255, 0 })]
    [InlineData("receipt.png", new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })]
    [InlineData("receipt.pdf", new byte[] { 37, 80, 68, 70, 45, 49 })]
    public async Task Accepts_allowed_receipt_formats_with_matching_signatures(string fileName, byte[] content)
    {
        var result = await PaymentReceiptValidator.ValidateAsync(CreateFile(fileName, content));
        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("receipt.exe", new byte[] { 255, 216, 255 })]
    [InlineData("receipt.jpg", new byte[] { 0, 0, 0 })]
    [InlineData("receipt.png", new byte[] { 137, 80, 78, 71 })]
    [InlineData("receipt.pdf", new byte[] { 37, 80, 68, 70 })]
    public async Task Rejects_disallowed_or_mismatched_receipts(string fileName, byte[] content)
    {
        var result = await PaymentReceiptValidator.ValidateAsync(CreateFile(fileName, content));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Exposes_only_the_four_supported_manual_payment_methods()
    {
        Assert.Equal(new[] { "JazzCash", "Easypaisa", "SadaPay", "BankTransfer" },
            PaymentMethodCodes.All.Select(item => item.Code));
    }

    private static IFormFile CreateFile(string fileName, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "Receipt", fileName);
    }
}
