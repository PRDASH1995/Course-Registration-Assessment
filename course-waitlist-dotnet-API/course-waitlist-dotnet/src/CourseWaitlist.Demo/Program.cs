using CourseWaitlist;
using CourseWaitlist.Demo.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
CourseWaitlistOptions options = DemoOptionsLoader.LoadAndValidate(
    builder.Configuration,
    builder.Environment);

builder.Services.AddSingleton(options);
builder.Services.AddSingleton<ICandidateRegistry, InMemoryCandidateRegistry>();
builder.Services.AddSingleton<IWaitlistDataStore>(provider => new JsonFileWaitlistDataStore(
    options.DataFilePath,
    provider.GetRequiredService<ILogger<JsonFileWaitlistDataStore>>()));
builder.Services.AddSingleton(provider => DemoOfferingFactory.Create(
    options,
    provider.GetRequiredService<ICandidateRegistry>(),
    provider.GetRequiredService<ILogger<CourseOffering>>()));
builder.Services.AddSingleton<ICandidateWaitlistService, CandidateWaitlistService>();
builder.Services.AddSingleton<IDemoInputValidator, DemoInputValidator>();
builder.Services.AddSingleton<IDemoApplication, DemoApplication>();

using IHost host = builder.Build();
host.Services.GetRequiredService<IDemoApplication>().Run();
