using Azure.Identity;
using Microsoft.Identity.Web;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web.TokenCacheProviders.InMemory;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SampleAuthApi.Extensions;
using SampleAuthApi.Options;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using Azure.Monitor.OpenTelemetry.AspNetCore;



var builder = WebApplication.CreateBuilder(args);
//------------------------------------------------------------------------------
//-------------------------START CONFIGURATION -----------------------------------
//------------------------------------------------------------------------------


//.............................IMPORTANT..................................
//ONE
//builder.Configuration["Key1"]: this command reads a configuration setting that can be defined in mny places:
//It checks for a value in the following order.
//The last win: so appsettings.json have the highest priority. Will overwrite the rest.
//#	Quelle	Beispiel
//1	Command-Line Argumente	--Key1=value
//2	Umgebungsvariablen (ohne ASPNETCORE_/DOTNET_-Prefix)	Key1=value
//3	User Secrets (nur Development)	dotnet user-secrets set Key1 value
//4	appsettings.{Umgebung}.json	appsettings.Development.json
//5	appsettings.json	"Key1": "value"

//TWO
//When we read the key vault, all the settings will be loaded , and then they can be accessed in the same way:
// KeyFromKeyVault: var valueValtSetting = builder.Configuration["KeyValtSetting"]


//.............................IMPORTANT..................................


//builder.Services.AddControllers();
//builder.Services.AddDatabaseServices(builder.Configuration);
//builder.Services.AddAuthenticationServices(builder.Configuration);
//builder.Services.AddCorsServices();



//This is for the redirect microsoft login
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Container Apps sits behind Envoy with dynamic internal IPs,
    // so we must clear the known proxy/network allow-lists.
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});


//--------------------------------------START LOADING KEYVAULT SETTINGS------------------------
// ---------------------------------------------------------
// 1KeyVaultUri loaded from the Container App Secret
// ---------------------------------------------------------
                                         
// we read the KeyVaultUrui from the environment variables
// the value reference to a url to the Key Vault
var keyVaultUri = builder.Configuration["KeyVaultUri"];


if (string.IsNullOrWhiteSpace(keyVaultUri))
{
    throw new InvalidOperationException("KeyVaultUri configuration value is missing.");
}
// ---------------------------------------------------------
// Key Vault integrate
// We access the key vault with the System Identity
// Then we can query durectly values from the Key Vault as:
// var clientSecret = builder.Configuration["AzureAdClientSecret2"];
// ---------------------------------------------------
builder.Configuration.AddAzureKeyVault(
    new Uri(keyVaultUri),
    new DefaultAzureCredential());    
//--------------------------------------END LOADING KEYVAULT SETTINGS------------------------


//----------------------------START AddApplicationInsightServices---------------------------------------------

// reading the connection string from the Key Vault
var ai_connectionString = builder.Configuration["applications-insights-connection-string"];
// Zusätzliche Instrumentierung VOR dem Distro registrieren
builder.Services.ConfigureOpenTelemetryTracerProvider((sp, b) => b
    .AddSource("sampleapi-platform")
    .AddEntityFrameworkCoreInstrumentation());

builder.Services.ConfigureOpenTelemetryMeterProvider((sp, b) => b
    .AddRuntimeInstrumentation());

// Distro bringt ASP.NET Core, HttpClient, SqlClient, ILogger, Standard-Metriken
builder.Services.AddOpenTelemetry()
    .UseAzureMonitor(o => o.ConnectionString = ai_connectionString);
//----------------------------END AddApplicationInsightServices--------------------------------------------------





builder.Services.AddHttpContextAccessor();

//Swagger
builder.Services.AddSwaggerDocumentation();

// Controllers
builder.Services.AddControllers();



//------------------START ADDING THE TOKEN THAT NEEDS TO BE PROVIDED BY A CLIENT APP TO HAVE ACCESS---------------
// ---------------------------------------------------------
// ServiceTokenOptions load (Tokens from the Key Vault)
// ---------------------------------------------------------
builder.Services.Configure<ServiceTokenOptions>(options =>
{
    var token1 = builder.Configuration["sampleapiplatform-token-client1"];

    if (string.IsNullOrWhiteSpace(token1))
    {
        throw new InvalidOperationException("Token 'sampleapiplatform-token-client1' is missing from Key Vault.");
    }

    options.ValidTokens.Add(token1);
});


// Token-Middleware registrieren: we registrate the service that will validate the x-token
builder.Services.AddSingleton<TokenValidationMiddleware>();
//------------------END ADDING THE TOKEN THAT NEEDS TO BE PROVIDED BY A CLIENT APP TO HAVE ACCESS---------------

//---------------------------START OAuth2.0-----------------------------------------
// ⭐ Register Authentication + JWT Bearer

// Authorization
builder.Services.AddControllersWithViews();


var clientId = builder.Configuration["AzureAd:ClientId"];
var appIdUri = builder.Configuration["AzureAd:Audience"];

// ---------------------------------------------------------
// 1) OIDC = Browser-Login (Redirect, Cookie-Session)
// ---------------------------------------------------------

var clientSecret = builder.Configuration["AzureAdClientSecret2"];


if (string.IsNullOrWhiteSpace(clientSecret))
{
    throw new InvalidOperationException("ClientSecret not found in Key Vault.");
}
builder.Configuration["AzureAd:ClientSecret"] = clientSecret;



//Authetication logging into Microsoft and getting to get the JWT
builder.Configuration["AzureAd:CallbackPath"] = "/signin-oidc";
builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"));

builder.Services.Configure<OpenIdConnectOptions>(
    OpenIdConnectDefaults.AuthenticationScheme,
    options =>
    {
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.SaveTokens = true;
        options.GetClaimsFromUserInfoEndpoint = false;
        options.Scope.Add("api://e4c2b81e-f125-45c4-ba3b-54380d2b83b7/access_as_user");
        // Surface login failures as readable text instead of a bare 500.
        options.Events.OnRemoteFailure = ctx =>
        {
            ctx.HandleResponse();
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            ctx.Response.ContentType = "text/plain";
            return ctx.Response.WriteAsync($"Login failed: {ctx.Failure?.Message}");
        };
    });




builder.Services.AddTokenAcquisition();
builder.Services.AddInMemoryTokenCaches();

builder.Services.AddAuthentication()
    .AddMicrosoftIdentityWebApi(
        jwtBearerOptions =>
        {
            jwtBearerOptions.MapInboundClaims = false;
            jwtBearerOptions.TokenValidationParameters.ValidAudiences = new[] { appIdUri, clientId };
            jwtBearerOptions.TokenValidationParameters.ClockSkew = TimeSpan.FromMinutes(2);
        },
        microsoftIdentityOptions =>
        {
            microsoftIdentityOptions.Instance = builder.Configuration["AzureAd:Instance"] ?? "https://login.microsoftonline.com/";
            microsoftIdentityOptions.TenantId  = builder.Configuration["AzureAd:TenantId"];
            microsoftIdentityOptions.ClientId  = builder.Configuration["AzureAd:ClientId"];
        },
        JwtBearerDefaults.AuthenticationScheme);

var scope = builder.Configuration["AzureAd:Scope"] ?? "access_as_user";

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AccessAsUser", policy =>
        policy.RequireAssertion(ctx =>
        {
            var scopeClaim = ctx.User.FindFirst(c => c.Type == "scp");
            if (scopeClaim is null) return false;

            return scopeClaim.Value
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Contains(scope, StringComparer.OrdinalIgnoreCase);
        }));
});
//---------------------------END OAuth2.0-----------------------------------------

//--------------------------START DAPR ---------------------------------------
builder.Services.AddHttpClient("dapr", client =>
{
    client.BaseAddress = new Uri("http://localhost:3500/");
    client.DefaultRequestHeaders.Add("Dapr-TimeoutInSeconds", "30");
}); 
//-------------------------END DAPR ---------------------------------------------

//------------------------------------------------------------------------------
//-------------------------END CONFIGURATION -----------------------------------
//------------------------------------------------------------------------------


var app = builder.Build();

// For the microsoft login ⭐ MUST be first — fixes Scheme/Host from X-Forwarded-* headers
app.UseForwardedHeaders();

//app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// --------------------START Validate X_TOKEN------------------------------
//Here we check if the token is valid or not
//put it before the authentication and Authorization
//blocks bots/scanners before they hit the auth logic
app.UseMiddleware<TokenValidationMiddleware>();
// --------------------START Validate X_TOKEN------------------------------


// ⭐ Authentication + Authorization middleware
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();