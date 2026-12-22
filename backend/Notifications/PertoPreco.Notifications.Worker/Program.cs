using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.BuildingBlocks.Messaging;
using PertoPreco.Notifications.Worker.Application;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("Notificações (Teams)", "Consome os eventos da plataforma e envia notificações ao Microsoft Teams via webhook.")
       .AddMessaging();
builder.Services.Configure<TeamsOptions>(builder.Configuration.GetSection(TeamsOptions.SectionName));
builder.Services.AddSingleton<DeliveryLog>();
builder.Services.AddHttpClient<ITeamsNotifier, TeamsNotifier>((sp, c) =>
    c.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Teams:TimeoutSeconds", 10)));
builder.Services.AddEventConsumer<TeamsEventHandler>(MessagingTopology.NotificationsTeams);

var app = builder.Build();
app.UseServiceDefaults();
app.Logger.LogInformation("Teams webhook configured: {Configured}", app.Services.GetRequiredService<ITeamsNotifier>().IsConfigured);
app.Run();

namespace PertoPreco.Notifications.Worker
{
    /// <summary>Marker used by WebApplicationFactory in integration tests.</summary>
    public sealed class NotificationsMarker;
}
