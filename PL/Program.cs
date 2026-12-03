using BLL.Services;
using BLL.Services.Interfaces;
using DAL;
using DAL.Repositories;
using DLL.Engines.Interfaces;
using DLL.Repositories.Interfaces;
using Microsoft.AspNetCore.Authentication.Cookies;
using PL.App;
using PL.App.Database.Migrations;
using PL.Hubs;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IChannelService, ChannelService>();
builder.Services.AddScoped<IMessageService, MessageService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IChannelRepository, ChannelRepository>();
builder.Services.AddScoped<IMessageRepository, MessageRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ISqlConnectionEngine, SqlConnectionEngine>();
builder.Services.AddSignalR();
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.LogoutPath = "/Logout";
        options.AccessDeniedPath = "/Login";
    });
builder.Services.AddAuthorization();

builder.Services.AddTransient<MigrationCommand>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios,see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
app.MapHub<ChatHub>("/chatHub").RequireAuthorization();

// This can probably be improved; but running a full MVVM page is overkill for a simple search endpoint
// Then, implementing an API layer is a bit out of the scope of this project, so this is a compromise for now
app.MapGet("/api/users/search", async (string query, ClaimsPrincipal user, IUserService userService) =>
{
    if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
    {
        return Results.Unauthorized();
    }

    return Results.Ok(await userService.SearchUsersAsync(query, userId));
})
    .RequireAuthorization();

app.MapGet("/api/groups/search", async (string query, ClaimsPrincipal user, IChannelService channelService) =>
{
    if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
    {
        return Results.Unauthorized();
    }

    return Results.Ok(await channelService.SearchPublicGroupsAsync(query, userId));
})
    .RequireAuthorization();

if (await CommandHandler.HandleAsync(app, args) is int exitCode)
{
    Environment.Exit(exitCode);
}

app.Run();
