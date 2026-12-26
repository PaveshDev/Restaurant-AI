using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.UnitTests;

public class NotificationPolicyTests
{
    [Fact]
    public void SundayBrazilReminderMovesToSaturdayAndWelcomeHasNoStopCode()
    {
        var restaurant = new Restaurant(Guid.NewGuid(),"Cafe","cafe");
        restaurant.ConfigureMessaging(restaurant.Messaging() with { TimeZoneId = "America/Sao_Paulo" });
        var slot = NotificationCalendar.ReminderSlot(restaurant,"+5511999999999",new DateOnly(2026,12,27));
        Assert.Equal(DayOfWeek.Saturday, NotificationCalendar.Local(restaurant,slot!.Value).DayOfWeek);
        Assert.True(NotificationCalendar.SmsOpen(restaurant,"+5511999999999",slot.Value));
        foreach (var kind in new[] {NotificationKind.Welcome, NotificationKind.PhoneVerificationCode})
        {
            var text = Templates.Render(Templates.Default(kind,ConsentType.MarketingSms),"Cafe","Guest","Offer","123456","","","link");
            Assert.DoesNotContain("STOP",text.Text);
            Assert.Null(text.Unsubscribe);
        }
    }
    [Theory]
    [InlineData("2027-02-21","2027-02-28",true)]
    [InlineData("2028-02-21","2028-02-28",false)]
    [InlineData("2028-02-22","2028-02-29",false)]
    [InlineData("2027-12-26","2028-01-02",false)]
    [InlineData("2027-05-03","2027-05-10",false)]
    public void LocalBirthday(string date,string target,bool leap)
    {
        var r = new Restaurant(Guid.NewGuid(), "Cafe","cafe");
        r.ConfigureMessaging(r.Messaging() with { TimeZoneId = "Asia/Colombo" });
        var instant = DateOnly.Parse(date).ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc).AddHours(-5);
        var day = DateOnly.FromDateTime(NotificationCalendar.Local(r, instant));
        Assert.Equal((DateOnly.Parse(target),leap),NotificationCalendar.BirthdayWindow(day,7));
    }

    [Fact]
    public void IdempotencySeparatesYearsAndChannels()
    {
        var tenant=Guid.NewGuid();
        var guest=Guid.NewGuid();
        string Key(string year,ConsentType channel=ConsentType.MarketingEmail) =>
            new Notification(tenant,guest,Guid.NewGuid(),NotificationKind.Birthday,channel,year,DateTime.UtcNow).IdempotencyKey;
        Assert.Equal(Key("2027"),Key("2027"));
        Assert.NotEqual(Key("2027"),Key("2028"));
        Assert.NotEqual(Key("2027"),Key("2027",ConsentType.MarketingSms));
    }

    [Fact]
    public void PolicyFailsClosed()
    {
        var gate=new ConsentGate();
        var g=new Gate(true,true,false,false,10,21,8,0,3,0,2,2,true);
        Assert.Null(gate.Block(g));
        Assert.Equal("disabled",gate.Block(g with {Enabled=false}));
        Assert.Equal("no_consent",gate.Block(g with {Consented=false}));
        Assert.Equal("suppressed",gate.Block(g with {Suppressed=true}));
        Assert.Equal("weekly_cap",gate.Block(g with {WeeklyCount=3}));
        Assert.Equal("monthly_quota",gate.Block(g with {Used=1}));
        Assert.Equal("quiet_hours",gate.Block(g with {Hour=21}));
        Assert.Equal("quiet_hours",gate.Block(g with {Hour=7}));
        Assert.Null(gate.Block(g with {Hour=8}));
        Assert.Equal("recipient_not_allowed",gate.Block(g with {Allowed=false}));
        Assert.Equal("no_consent",gate.Block(g with {Transactional=true,Consented=false}));
    }

    [Fact]
    public void OnlyApprovedFieldsExpandOnce()
    {
        var t=Templates.Default(NotificationKind.Welcome,ConsentType.MarketingEmail);
        Assert.Throws<DomainException>(()=>Templates.Validate(t with {Body="{{secret}}"}));
        Assert.Throws<DomainException>(()=>Templates.Validate(t with {Body="{{bad"}));
        var r=Templates.Render(t,"<Cafe>","Mary","{{rewardCode}}","sample","tomorrow","","https://example.test/stop");
        Assert.Contains("&lt;Cafe&gt;",r.Html);
        Assert.Contains("{{rewardCode}}",r.Text);
        Assert.Contains("https://example.test/stop",r.Html);
        Assert.Equal(("GSM-7",1),Templates.Count(new string('^',80)));
        Assert.Equal(("GSM-7",2),Templates.Count(new string('A',161)));
        Assert.Equal(("Unicode",2),Templates.Count(new string('\u4e00',71)));
    }

    [Fact]
    public void VerificationExpiresIsSingleUseAndLocksAfterFiveGuesses()
    {
        var now=DateTime.UtcNow;
        PhoneChallenge New()=>new(Guid.NewGuid(),Guid.NewGuid(),"sample","001234",now);
        var c=New();
        Assert.NotEqual("001234",c.CodeHash);
        Assert.True(c.Verify("001234",now));
        Assert.False(c.Verify("001234",now));
        Assert.False(New().Verify("001234",now.AddMinutes(5)));
        c=New();
        for(var i=0;i<5;i++) Assert.False(c.Verify("000000",now));
        Assert.False(c.Verify("001234",now));
    }
}
