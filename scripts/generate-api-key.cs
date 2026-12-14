// Usage: dotnet run scripts/generate-api-key.cs staging|live
// Prints a new Odoo API key and its hash. Nothing is saved, so copy the key now.
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

if (args is not ["staging" or "live"])
{
    Console.Error.WriteLine("Usage: dotnet run scripts/generate-api-key.cs staging|live");
    return 1;
}

var environment = args[0];
var key = $"cibn_{environment}_{Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32))}";
var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

Console.WriteLine($"API key for Odoo ({environment}), shown once:\n  {key}\n");
Console.WriteLine($"Setting for the {environment} API:\n  ODOO_API_KEY_SHA256={hash}");
return 0;
