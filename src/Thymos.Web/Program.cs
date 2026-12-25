using System.Globalization;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using Thymos.Coeur;
using Thymos.Ecrans;
using Thymos.Web;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Mots.Francais;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Racine>("#app");
builder.Services.AjouterThymos();
builder.Services.AddSingleton<IStockage>(s => new StockageIndexedDb(s.GetRequiredService<IJSRuntime>()));
builder.Services.AddScoped<IAppareil, Navigateur>();

await builder.Build().RunAsync();
