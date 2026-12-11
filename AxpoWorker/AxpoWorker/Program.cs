using AxpoWorker;
using AxpoWorker.Models;
using AxpoWorker.Services;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<WorkerSettings>(builder.Configuration);
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<WorkerSettings>>().Value);

builder.Services.AddSingleton<IPowerTradeGateway, PowerServiceGateway>();
builder.Services.AddSingleton<ReportService>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
