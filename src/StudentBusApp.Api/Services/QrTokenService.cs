using System.Security.Cryptography;

namespace StudentBusApp.Api.Services;

public interface IQrTokenService
{
    string GenerateToken();
    string GenerateStudentCode();
}

// Tokens are random and carry no student data — scanning one only ever
// yields an opaque ID that the server looks up. Nothing about the student
// (name, grade, etc.) is recoverable from the QR itself.
public class QrTokenService : IQrTokenService
{
    public string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public string GenerateStudentCode()
    {
        // STU-7F92A1 style: 6 random uppercase hex chars.
        var bytes = RandomNumberGenerator.GetBytes(3);
        var suffix = Convert.ToHexString(bytes); // already uppercase
        return $"STU-{suffix}";
    }
}
