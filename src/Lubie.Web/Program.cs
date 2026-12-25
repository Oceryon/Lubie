using System.Globalization;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using Lubie.Coeur;
using Lubie.Ecrans;
using Lubie.Web;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Mots.Francais;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Racine>("#app");
builder.Services.AjouterLubie();
builder.Services.AddSingleton<IStockage>(s => new StockageIndexedDb(s.GetRequiredService<IJSRuntime>()));
builder.Services.AddScoped<IAppareil, Navigateur>();

await builder.Build().RunAsync();
