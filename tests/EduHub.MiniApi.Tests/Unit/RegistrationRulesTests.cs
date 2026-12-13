using EduHub.MiniApi.Rules;

namespace EduHub.MiniApi.Tests.Unit;

/// <summary>3.1: unit tests for the pure rules in RegistrationRules (no database, no HTTP).</summary>
public class RegistrationRulesTests
{
    // Example (given): one [Fact] written with the AAA pattern.
    [Fact]
    public void HasSeat_KhoaConCho_TraTrue()
    {
        // Arrange
        const int capacity = 30;
        const int active = 10;

        // Act
        var result = RegistrationRules.HasSeat(capacity, active);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void HasSeat_ConDungMotCho_TraTrue()
    {
        var result = RegistrationRules.HasSeat(capacity: 30, activeCount: 29);

        Assert.True(result);
    }

    [Fact]
    public void HasSeat_KhoaDaDay_TraFalse()
    {
        var result = RegistrationRules.HasSeat(capacity: 30, activeCount: 30);

        Assert.False(result);
    }

    [Fact]
    public void HasSeat_VuotQuaSucChua_TraFalse()
    {
        var result = RegistrationRules.HasSeat(capacity: 30, activeCount: 31);

        Assert.False(result);
    }

    [Theory]
    [InlineData("pending", "confirmed")]
    [InlineData("pending", "cancelled")]
    [InlineData("confirmed", "cancelled")]
    public void CanChangeStatus_ChuyenTrangThaiHopLe_TraTrue(string from, string to)
    {
        var result = RegistrationRules.CanChangeStatus(from, to);

        Assert.True(result);
    }

    [Theory]
    [InlineData("cancelled", "pending")]
    [InlineData("cancelled", "confirmed")]
    [InlineData("cancelled", "cancelled")]
    [InlineData("confirmed", "pending")]
    [InlineData("pending", "pending")]
    [InlineData("confirmed", "confirmed")]
    [InlineData("unknown", "confirmed")]
    public void CanChangeStatus_ChuyenTrangThaiKhongHopLe_TraFalse(string from, string to)
    {
        var result = RegistrationRules.CanChangeStatus(from, to);

        Assert.False(result);
    }

    [Theory]
    [InlineData("confirmed")]
    [InlineData("cancelled")]
    public void IsValidTargetStatus_TrangThaiHopLe_TraTrue(string status)
    {
        var result = RegistrationRules.IsValidTargetStatus(status);

        Assert.True(result);
    }

    [Theory]
    [InlineData("Confirmed")]
    [InlineData("CANCELLED")]
    [InlineData("pending")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void IsValidTargetStatus_TrangThaiKhongHopLe_TraFalse(string? status)
    {
        var result = RegistrationRules.IsValidTargetStatus(status);

        Assert.False(result);
    }
}
