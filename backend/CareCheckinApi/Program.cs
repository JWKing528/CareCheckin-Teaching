using CareCheckinApi.Filters;
using CareCheckinApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.PropertyNamingPolicy = null); // JSON 欄位名稱照 C# 屬性，不轉小寫

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    var xml = Path.Combine(AppContext.BaseDirectory, $"{typeof(Program).Assembly.GetName().Name}.xml");
    c.IncludeXmlComments(xml);
});

// 服務註冊
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<LineAuthService>();       // 驗證 LIFF idToken
builder.Services.AddHttpClient<LineMessagingClient>();   // 呼叫 LINE Reply API
builder.Services.AddScoped<LineAuthFilter>();            // 控制器上用 [ServiceFilter(typeof(LineAuthFilter))]
builder.Services.AddScoped<ScheduleRepository>();

// 開發階段先開放所有來源，之後上線再收緊
builder.Services.AddCors(o => o.AddPolicy("dev",
    p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("dev");
app.MapControllers();
app.Run();
