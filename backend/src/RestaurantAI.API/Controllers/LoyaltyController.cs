using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Infrastructure.Services;
using static RestaurantAI.Infrastructure.Services.LoyaltyService;

namespace RestaurantAI.API.Controllers;

[ApiController, Route("api/loyalty"), Authorize(Roles = "RestaurantOwner,RestaurantManager,RestaurantStaff,Cashier")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LoyaltyController(LoyaltyService service) : ControllerBase
{
    const string Managers = "RestaurantOwner,RestaurantManager";

    [Authorize(Roles = Managers + ",Cashier"), HttpPost("lookup"), EnableRateLimiting("loyalty")]
    public Task<object> Lookup(Search input)
    => service.Lookup(input);

    [Authorize(Roles = Managers + ",Cashier"), HttpPost("orders/{id:guid}/{operation:regex(^(attach|paid)$)}")]
    public Task<object> Order(Guid id, string operation, LinkOrder request)
    => service.Order(id, operation, request);

    [Authorize(Roles = Managers + ",Cashier"), HttpPost("rewards/{id:guid}/redeem")]
    public Task<object> Redeem(Guid id, RedeemRequest input)
    => service.Redeem(id, input);

    [Authorize(Roles = "RestaurantManager"), HttpPost("rewards/{id:guid}/void")]
    public Task<bool> Void(Guid id, Change input)
    => service.Void(id, input);

    [Authorize(Roles = Managers), HttpPost("customers/{id:guid}/adjust")]
    public Task<bool> Adjust(Guid id, Change input)
    => service.Adjust(id, input);

    [Authorize(Roles = Managers), HttpPost("ledger/{id:guid}/reverse")]
    public Task<bool> Reverse(Guid id, Change input)
    => service.Reverse(id, input);

    [HttpGet("settings")]
    public Task<object> Settings()
    => service.Settings();

    [Authorize(Roles = Managers), HttpPut("settings")]
    public Task<bool> Configure(Rules input)
    => service.Configure(input);

    [Authorize(Roles = Managers), HttpPut("catalogue")]
    public Task<Guid> Save(CatalogueItem item)
    => service.Save(item);

    [Authorize(Roles = Managers + ",Cashier"), HttpPost("customers/{id:guid}/exchange/{item:guid}")]
    public Task<object> Exchange(Guid id, Guid item)
    => service.Exchange(id, item);

    [Authorize(Roles = Managers + ",Cashier"), HttpPost("customers/{id:guid}/wallet"), HttpDelete("customers/{id:guid}/wallet")]
    public Task<object> WalletLink(Guid id)
    => service.WalletLink(id, HttpMethods.IsDelete(Request.Method));

    [AllowAnonymous, HttpGet("~/api/public/wallet/{token}")]
    public Task<object> Wallet(string token)
    => service.Wallet(token);

    [AllowAnonymous, HttpGet("~/api/public/refer/{token}")]
    public Task<object> Offer(string token)
    => service.Offer(token);

    [AllowAnonymous, EnableRateLimiting("loyalty"), HttpPost("~/api/public/refer/{token}/otp")]
    public Task<bool> Otp(string token, OtpRequest input)
    => service.Otp(token, input);

    [AllowAnonymous, EnableRateLimiting("loyalty"), HttpPost("~/api/public/refer/{token}")]
    public Task<object> Join(string token, PublicSignupRequest input)
    => service.Join(token, input);
}
