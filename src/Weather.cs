using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace StillNotch
{
    internal sealed class Weather
    {
        private readonly string path;
        private string cachedZip;
        private Location cachedLocation;
        private Reading cachedReading;
        private DateTime expires;

        internal Weather(string directory)
        {
            path = Path.Combine(directory, "weather-zip.txt");
        }

        internal sealed class Reading
        {
            internal string Place;
            internal string Temperature;
            internal string Condition;
        }

        private sealed class Location
        {
            internal string Place;
            internal double Latitude;
            internal double Longitude;
        }

        internal string SavedZip()
        {
            try
            {
                string zip = File.ReadAllText(path).Trim();
                return ValidZip(zip) ? zip : "";
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }

        internal static bool ValidZip(string zip)
        {
            return Regex.IsMatch(zip, @"\A[0-9]{5}\z");
        }

        internal Reading Read(string zip)
        {
            if (!ValidZip(zip))
                throw new ArgumentException("Enter a 5-digit US ZIP code.");
            if (zip == cachedZip && cachedReading != null && DateTime.UtcNow < expires)
                return cachedReading;

            Location location = zip == cachedZip ? cachedLocation : Find(zip);
            var query = string.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,weather_code&temperature_unit=fahrenheit",
                location.Latitude, location.Longitude);
            var response = Json(query);
            var current = (Dictionary<string, object>)response["current"];
            double temperature = Convert.ToDouble(current["temperature_2m"], CultureInfo.InvariantCulture);
            int code = Convert.ToInt32(current["weather_code"], CultureInfo.InvariantCulture);
            var reading = new Reading
            {
                Place = location.Place,
                Temperature = Math.Round(temperature).ToString(CultureInfo.CurrentCulture) + "�F",
                Condition = Describe(code)
            };
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, zip);
            cachedZip = zip;
            cachedLocation = location;
            cachedReading = reading;
            expires = DateTime.UtcNow.AddMinutes(20);
            return reading;
        }

        private static Location Find(string zip)
        {
            var response = Json("https://api.zippopotam.us/us/" + zip);
            var places = (object[])response["places"];
            if (places.Length == 0)
                throw new InvalidDataException("ZIP code unavailable.");
            var place = (Dictionary<string, object>)places[0];
            return new Location
            {
                Place = (string)place["place name"],
                Latitude = double.Parse((string)place["latitude"], CultureInfo.InvariantCulture),
                Longitude = double.Parse((string)place["longitude"], CultureInfo.InvariantCulture)
            };
        }

        private static Dictionary<string, object> Json(string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = 7000;
            request.ReadWriteTimeout = 7000;
            request.AllowAutoRedirect = false;
            request.UserAgent = "StillNotch/" + Program.Version.ToString(3);
            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
            {
                var buffer = new char[32769];
                int length = reader.ReadBlock(buffer, 0, buffer.Length);
                if (length >= buffer.Length)
                    throw new InvalidDataException("Weather response was too large.");
                return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(new string(buffer, 0, length));
            }
        }

        private static string Describe(int code)
        {
            switch (code)
            {
                case 0: return "Clear";
                case 1: return "Mostly clear";
                case 2: return "Partly cloudy";
                case 3: return "Overcast";
                case 45:
                case 48: return "Fog";
                case 95:
                case 96:
                case 99: return "Thunderstorms";
            }
            if (code >= 51 && code <= 57) return "Drizzle";
            if (code >= 61 && code <= 67 || code >= 80 && code <= 82) return "Rain";
            if (code >= 71 && code <= 77 || code >= 85 && code <= 86) return "Snow";
            return "Conditions unavailable";
        }
    }
}

