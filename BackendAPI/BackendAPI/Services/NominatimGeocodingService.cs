using BackendAPI.DTO;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace BackendAPI.Services
{
    public class NominatimGeocodingService : IGeocodingService
    {
        private readonly HttpClient _httpClient;

        /* used to control how many usage of the GetCoordinats endpoint at the time
         * and delay between usage*/
        private static readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1); // only one instanse at one time
        private static DateTime _lastCall = DateTime.MinValue;

        public NominatimGeocodingService(IHttpClientFactory factory) // has to be factory to work
        {
            _httpClient = factory.CreateClient("NominatimAPI");
        }

        public async Task<CoordinatesDTO> GetCoordinatesAsync (string address) 
        {
            await _semaphore.WaitAsync();
            try
            {
                var timeSinceLastCall = DateTime.UtcNow - _lastCall;
                if (timeSinceLastCall < TimeSpan.FromSeconds(1))
                {
                    await Task.Delay(TimeSpan.FromSeconds(1) - timeSinceLastCall);
                }

                string query = $"search?q={address}&format=json&limit=1";
                HttpResponseMessage httpResponseMessage = await _httpClient.GetAsync(query);

                string responseContent = await httpResponseMessage.Content.ReadAsStringAsync();
                var coordinates = JsonSerializer.Deserialize<List<CoordinatesDTO>>(responseContent);
                
                _lastCall = DateTime.UtcNow;
                
                return coordinates.FirstOrDefault();
            }
            catch (Exception ex) 
            {
                throw new Exception ("No coordinates" , ex);
            }
            finally
            {
                _semaphore.Release();
            }
        }
    }
}
