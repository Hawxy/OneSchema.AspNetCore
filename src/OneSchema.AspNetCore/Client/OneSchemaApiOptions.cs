/*
   Copyright 2026 Hawxy (JT)

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.
 */
namespace OneSchema.AspNetCore.Client;

/// <summary>
/// Options for configuring the OneSchema API client.
/// </summary>
public class OneSchemaApiOptions : IOneSchemaSettings
{
    /// <summary>
    /// Base address for the US region (<c>https://api.oneschema.co</c>). This is the default.
    /// </summary>
    public static Uri UnitedStatesBaseAddress { get; } = new("https://api.oneschema.co");

    /// <summary>
    /// Base address for the EU region (<c>https://api.eu.oneschema.co</c>).
    /// </summary>
    public static Uri EuropeBaseAddress { get; } = new("https://api.eu.oneschema.co");

    /// <summary>
    /// Base address for the Canadian region (<c>https://api.ca.oneschema.co</c>).
    /// </summary>
    public static Uri CanadaBaseAddress { get; } = new("https://api.ca.oneschema.co");
    
    /// <summary>
    /// Base address for the Australian region (<c>https://api.au.oneschema.co</c>).
    /// </summary>
    public static Uri AustraliaBaseAddress { get; } =  new("https://api.au.oneschema.co");

    /// <summary>
    /// The OneSchema API key, sent via the <c>X-API-KEY</c> header.
    /// </summary>
    public required string ApiKey { get; set; }

    /// <summary>
    /// The base address of the OneSchema API. Defaults to <see cref="UnitedStatesBaseAddress"/>.
    /// </summary>
    public Uri BaseAddress { get; set; } = UnitedStatesBaseAddress;

    /// <summary>
    /// The OneSchema region, as a shorthand for its <see cref="BaseAddress"/>; in configuration,
    /// <c>"Region": "Australia"</c>. <see langword="null"/> when the base address is not a region's.
    /// </summary>
    public OneSchemaRegion? Region
    {
        get => Regions.Where(x => x.Address == BaseAddress).Select(x => (OneSchemaRegion?)x.Region).FirstOrDefault();
        set => BaseAddress = Regions.Where(x => x.Region == value).Select(x => x.Address).FirstOrDefault() ?? BaseAddress;
    }

    private static readonly (OneSchemaRegion Region, Uri Address)[] Regions =
    [
        (OneSchemaRegion.UnitedStates, UnitedStatesBaseAddress),
        (OneSchemaRegion.Europe, EuropeBaseAddress),
        (OneSchemaRegion.Canada, CanadaBaseAddress),
        (OneSchemaRegion.Australia, AustraliaBaseAddress),
    ];

    /// <summary>
    /// Whether <see cref="ApiKey"/> is set (not blank).
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    IEnumerable<string> IOneSchemaSettings.MissingSettings => IsConfigured ? [] : [nameof(ApiKey)];
}

/// <summary>
/// The regions OneSchema hosts its API in.
/// </summary>
public enum OneSchemaRegion
{
    /// <summary><c>https://api.oneschema.co</c></summary>
    UnitedStates,

    /// <summary><c>https://api.eu.oneschema.co</c></summary>
    Europe,

    /// <summary><c>https://api.ca.oneschema.co</c></summary>
    Canada,

    /// <summary><c>https://api.au.oneschema.co</c></summary>
    Australia,
}
