using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Repository;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddResponseCompression(o =>
    o.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes
        .Concat(["font/ttf", "application/x-font-ttf"]));

var contentRoot = ProjectMediaExtensions.ResolveContentRoot(
    builder.Configuration, builder.Environment.ContentRootPath);

// Throws (so the site does not start) when content has errors; the message names every file and field.
var content = ContentStartup.LoadOrThrow(contentRoot);
builder.Services.AddSingleton(content);
builder.Services.AddSingleton(new ContentRootPath(contentRoot));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseResponseCompression();
app.UseRouting();

app.UseProjectMedia(contentRoot, folder => content.Projects.Any(p =>
    string.Equals(p.Folder, folder, StringComparison.Ordinal) && string.Equals(p.Slug, folder, StringComparison.Ordinal)));

app.MapGet(CvPdf.UrlPath, () =>
    CvPdf.Find(contentRoot) is { } pdf
        ? Results.File(pdf.PhysicalPath, "application/pdf", enableRangeProcessing: true)
        : Results.NotFound());

// Content is loaded (or startup throws) before this point, so a response here means the site is up with valid content.
app.MapGet("/healthz", (HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    return Results.Text("ok", "text/plain");
});

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
