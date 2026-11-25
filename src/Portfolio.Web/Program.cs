using Portfolio.Web.Content.Media;
using Portfolio.Web.Content.Repository;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();

var contentRoot = ProjectMediaExtensions.ResolveContentRoot(
    builder.Configuration, builder.Environment.ContentRootPath);

// Errors are ignored here; #18 (content validation) reuses this store and decides how to report them.
var content = ContentLoader.Load(contentRoot).Store;
builder.Services.AddSingleton(content);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseRouting();

app.UseProjectMedia(contentRoot, folder => content.Projects.Any(p =>
    string.Equals(p.Folder, folder, StringComparison.Ordinal) && string.Equals(p.Slug, folder, StringComparison.Ordinal)));

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
