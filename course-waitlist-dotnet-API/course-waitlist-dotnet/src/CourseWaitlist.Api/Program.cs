using System.Text.Json.Serialization;
using CourseWaitlist;
using CourseWaitlist.Api.Helpers;
using CourseWaitlist.Api.Infrastructure;
using CourseWaitlist.Api.Services;

var builder = WebApplication.CreateBuilder(args);
CourseWaitlistOptions options = CourseWaitlistOptionsHelper.LoadAndValidate(
    builder.Configuration,
    builder.Environment);

builder.Services.AddControllers()
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(swagger =>
    swagger.SwaggerDoc("v1", new() { Title = "Course Waitlist API", Version = "v1" }));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<ICandidateRegistry, InMemoryCandidateRegistry>();
builder.Services.AddSingleton<IWaitlistDataStore>(provider => new JsonFileWaitlistDataStore(
    options.DataFilePath,
    provider.GetRequiredService<ILogger<JsonFileWaitlistDataStore>>()));
builder.Services.AddSingleton(provider => CourseOfferingFactory.Create(
    options,
    provider.GetRequiredService<ICandidateRegistry>(),
    provider.GetRequiredService<ILogger<CourseOffering>>()));
builder.Services.AddSingleton<ICandidateWaitlistService, CandidateWaitlistService>();
builder.Services.AddSingleton<ICandidateQueryService, CandidateQueryService>();
builder.Services.AddSingleton<ICandidateApiService, CandidateApiService>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.Run();
