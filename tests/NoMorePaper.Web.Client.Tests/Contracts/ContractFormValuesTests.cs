using System.Globalization;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Contracts;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Contracts;

public sealed class ContractFormValuesTests
{
    private static readonly CultureInfo s_de = CultureInfo.GetCultureInfo("de-DE");

    private static ContractFormValues Valid() => new() { Provider = " Stadtwerke " };

    [Fact]
    public void Check_TrimsAndSendsWhatWasTyped()
    {
        var values = new ContractFormValues
        {
            Commodity = CommodityDto.Gas,
            Provider = " Stadtwerke ",
            ContractNumber = " 4711 ",
            IsPrivate = true,
            Start = new DateOnly(2026, 1, 1),
            InitialMonths = "12",
            RenewalMonths = "12",
            NoticeValue = "6",
            NoticeUnit = NoticeUnitDto.Weeks,
            Prepayment = "85,50",
            TargetPrice = "0,0845",
        };

        var check = values.Check(s_de);

        Assert.Null(check.Field);
        Assert.Equal(
            new ContractSaveDto(
                CommodityDto.Gas, "Stadtwerke", "4711", true, new ContractTermDto(new DateOnly(2026, 1, 1), 12, 12),
                new NoticePeriodDto(6, NoticeUnitDto.Weeks), new MoneyDto(85.50m, "EUR"), 0.0845m),
            check.Save);
    }

    [Fact]
    public void Check_AllowsEveryOptionalFieldToStayEmpty()
    {
        var check = Valid().Check(s_de);

        Assert.Equal(new ContractSaveDto(CommodityDto.Electricity, "Stadtwerke", null, false, null, null, null, null), check.Save);
    }

    [Theory]
    [InlineData("", ContractFormField.Provider)]
    [InlineData("   ", ContractFormField.Provider)]
    public void Check_NeedsAProvider(string provider, string field) =>
        Assert.Equal(field, new ContractFormValues { Provider = provider }.Check(s_de).Field);

    [Fact]
    public void Check_NamesTheFirstWrongField()
    {
        var tooLong = Valid();
        tooLong.Provider = new string('x', 101);
        var number = Valid();
        number.ContractNumber = new string('1', 65);
        var months = Valid();
        months.Start = new DateOnly(2026, 1, 1);
        months.InitialMonths = "121";
        var renewal = Valid();
        renewal.Start = new DateOnly(2026, 1, 1);
        renewal.RenewalMonths = "x";
        var noStart = Valid();
        noStart.InitialMonths = "12";
        var notice = Valid();
        notice.NoticeValue = "53";
        var prepayment = Valid();
        prepayment.Prepayment = "-1";
        var target = Valid();
        target.TargetPrice = "0,1234567";

        Assert.Equal(
            [
                ContractFormField.Provider, ContractFormField.Number, ContractFormField.Initial, ContractFormField.Renewal,
                ContractFormField.Start, ContractFormField.Notice, ContractFormField.Prepayment, ContractFormField.Target,
            ],
            new[] { tooLong, number, months, renewal, noStart, notice, prepayment, target }.Select(values => values.Check(s_de).Field));
    }

    [Theory]
    [InlineData(NoticeUnitDto.Days, "366", true)]
    [InlineData(NoticeUnitDto.Days, "367", false)]
    [InlineData(NoticeUnitDto.Weeks, "52", true)]
    [InlineData(NoticeUnitDto.Months, "24", true)]
    [InlineData(NoticeUnitDto.Months, "25", false)]
    public void Check_LimitsTheNoticePerUnit(NoticeUnitDto unit, string value, bool right)
    {
        var values = Valid();
        values.NoticeUnit = unit;
        values.NoticeValue = value;

        Assert.Equal(right, values.Check(s_de).Save is not null);
    }

    [Fact]
    public void From_ShowsAContractAsItWillBeTyped()
    {
        var contract = new ContractDto(
            Guid.CreateVersion7(), CommodityDto.Water, "Wasserwerk", null, ContractStateDto.Active, false, true,
            new ContractTermDto(new DateOnly(2025, 3, 1), 24, 12), new NoticePeriodDto(1, NoticeUnitDto.Months), new MoneyDto(40m, "EUR"), 0.5m, null, null, null);

        var values = ContractFormValues.From(contract, s_de);

        Assert.Equal(
            ("Wasserwerk", string.Empty, "24", "12", "1", NoticeUnitDto.Months, "40,00", "0,50"),
            (values.Provider, values.ContractNumber, values.InitialMonths, values.RenewalMonths, values.NoticeValue, values.NoticeUnit, values.Prepayment, values.TargetPrice));
        Assert.Equal(new DateOnly(2025, 3, 1), values.Start);
    }

    [Fact]
    public void ErrorKey_IsTheFieldNameCapitalised() =>
        Assert.Equal("CtFormErrorPrepayment", ContractFormField.ErrorKey(ContractFormField.Prepayment));
}
