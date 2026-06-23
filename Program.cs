var builder = WebApplication.CreateBuilder(args);

AppDomain.CurrentDomain.SetData("DataDirectory", Path.Combine(builder.Environment.ContentRootPath, "Data"));

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<GestionAsistenciasWeb.Data.DataBaseHelper>();
builder.Services.AddScoped<GestionAsistenciasWeb.Services.IEmailSender, GestionAsistenciasWeb.Services.EmailSender>();

var app = builder.Build();

// Seed and self-heal the database dynamically at startup
using (var scope = app.Services.CreateScope())
{
    var dbHelper = scope.ServiceProvider.GetRequiredService<GestionAsistenciasWeb.Data.DataBaseHelper>();
    dbHelper.SeedDatabaseIfNeededAsync().GetAwaiter().GetResult();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();


app.Run();// Trigger restart comment
