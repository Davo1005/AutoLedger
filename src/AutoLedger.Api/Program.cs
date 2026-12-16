using AutoLedger;

var application = await LedgerHost.CreateAsync(WebApplication.CreateBuilder(args));
await application.RunAsync();
