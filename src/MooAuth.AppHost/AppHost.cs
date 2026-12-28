using Asm.MooAuth.AppHost.Configuration;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

var sqlConfig = builder.Configuration.GetSection("SqlServer").Get<SqlServer>() ?? new SqlServer();

IResourceBuilder<IResourceWithConnectionString> mooAuthDb;

if (sqlConfig.Enabled)
{
    // Set up SQL Server container

    var sql = builder.AddSqlServer("sql-server", port: 62980)
        .WithLifetime(ContainerLifetime.Persistent);

    if (String.IsNullOrWhiteSpace(sqlConfig.DataBindMount))
    {
        sql = sql.WithDataVolume("MooAuthData");
    }
    else
    {
        sql = sql.WithDataBindMount(sqlConfig.DataBindMount);
    }

    mooAuthDb = sql.AddDatabase("MooAuth");

    builder.AddSqlProject("mooauth-database-project", "../MooAuth.Database/MooAuth.Database.sqlproj")
        .WithReference(mooAuthDb);
}
else
{
    // Use an existing SQL Server

    mooAuthDb = builder.AddConnectionString("MooAuth");

    builder.AddSqlProject("mooauth-database-project", "../MooAuth.Database/MooAuth.Database.sqlproj")
        .WithReference(mooAuthDb);
}

var api = builder.AddDotnetProject("mooauth-api", "../MooAuth.Api", options =>
{
    options.LaunchProfileName = "API Only";
})
    .WithReference(mooAuthDb)
    .WithHttpHealthCheck("/healthz");

if (sqlConfig.Enabled)
{
    api.WaitFor(mooAuthDb);
}

builder.AddJavaScriptApp("mooauth-app", "../MooAuth.Web.App", "start")
    .WithReference(api)
    .WaitFor(api)
    .WithHttpsEndpoint(port: 3006, isProxied: false)
    .WithEndpoint("https", e => e.TargetHost = "mooauth.dev.localhost");

builder.Build().Run();
