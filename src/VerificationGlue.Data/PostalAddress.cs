using System;

namespace VerificationGlue.Data;

/// <summary>
/// An address whose parts agree, as <see cref="EnglishData.Address"/> draws it: the state is the city's when the city
/// is real, the postal code is one of the state's, and the point is near a real city of the address's country.
/// </summary>
public sealed class PostalAddress
{
    /// <summary>An address of the parts given.</summary>
    public PostalAddress(string street, string city, string state, string stateCode, string postalCode, string country, string countryCode, double latitude, double longitude)
    {
        ArgumentNullException.ThrowIfNull(street);
        ArgumentNullException.ThrowIfNull(city);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(stateCode);
        ArgumentNullException.ThrowIfNull(postalCode);
        ArgumentNullException.ThrowIfNull(country);
        ArgumentNullException.ThrowIfNull(countryCode);
        Street = street;
        City = city;
        State = state;
        StateCode = stateCode;
        PostalCode = postalCode;
        Country = country;
        CountryCode = countryCode;
        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>The first line, such as <c>4127 Ashford Lane</c>.</summary>
    public string Street { get; }

    /// <summary>The city, such as <c>Northbrook</c>.</summary>
    public string City { get; }

    /// <summary>The state's name, such as <c>Ohio</c>.</summary>
    public string State { get; }

    /// <summary>The state's postal abbreviation, such as <c>OH</c>.</summary>
    public string StateCode { get; }

    /// <summary>The postal code, such as <c>43215</c>.</summary>
    public string PostalCode { get; }

    /// <summary>The country's name, such as <c>United States</c>.</summary>
    public string Country { get; }

    /// <summary>The country's ISO 3166 alpha-2 code, such as <c>US</c>.</summary>
    public string CountryCode { get; }

    /// <summary>The latitude in degrees, from -90 to 90.</summary>
    public double Latitude { get; }

    /// <summary>The longitude in degrees, from -180 to 180.</summary>
    public double Longitude { get; }
}
