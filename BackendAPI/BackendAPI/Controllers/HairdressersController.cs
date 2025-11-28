using BackendAPI.Data;
using BackendAPI.DTO;
using BackendAPI.Models;
using BackendAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Net;

namespace BackendAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class HairdressersController : ControllerBase
    {
        private readonly MaMaDbContext _context;
        private readonly IGeocodingService _geocodingService;
        private readonly ITreatmentService _treatmentService;

        public HairdressersController(MaMaDbContext context, 
            IGeocodingService geocodingService, 
            ITreatmentService treatmentService)
        {
            _context = context;
            _geocodingService = geocodingService;
            _treatmentService = treatmentService;
        }

        // Method Get coordinates for address input 
        private async Task<CoordinatesDTO> Coordinats (string address)
        {
            CoordinatesDTO addressToCoordinates = await _geocodingService.GetCoordinatesAsync(address);

            return addressToCoordinates;
        }

        // Get all hairdressers or ?address=... will return hairdressers close to the address 
        [HttpGet]
        public async Task<ActionResult<SearchDTO>> GetCoordinatsHairdressersTreatments([FromQuery] string? address)
        {
            try
            {
                List<Hairdresser> hairdressers = new();
                CoordinatesDTO? coordinats = new();

                if (!string.IsNullOrEmpty(address)) // return hairdressers within 10km of the address
                {
                    // convert address to coodinats
                    coordinats = await Coordinats(address);

                    if (coordinats == null)
                    {
                        return BadRequest("Address could not be converted to coordinates.");
                    }

                    if (!double.TryParse(coordinats.Lat, CultureInfo.InvariantCulture, out double latitude) ||
                        !double.TryParse(coordinats.Lng, CultureInfo.InvariantCulture, out double longtitude))
                    {
                        return BadRequest("Unable to convert address to valid coordinates.");
                    }
                    
                    hairdressers = await _context.Hairdressers.FromSqlRaw(@"
                        SELECT * FROM ""Hairdressers""
                        WHERE ST_DWithin(   geography(ST_MakePoint(""Lng"", ""Lat"")),
                                            geography(ST_MakePoint({0}, {1})), {2} * 1000)", 
                                            longtitude, latitude, 10).ToListAsync();
                }
                else
                {
                    hairdressers = await _context.Hairdressers.ToListAsync(); // get all 
                }

                // convert List<Hairdresser> to List<HairdresserWithTreatmentDTO> and get tratments + prices           
                var hairdressersWithTreatmentsDTOs = hairdressers.Select(x => new HairdresserWithTreatmentsDTO
                {
                    ID = x.ID,
                    SalonName = x.SalonName,
                    Website = x.Website,
                    Lat = x.Lat,
                    Lng = x.Lng,
                    // get treatments and prices  
                    //// for now - dummy randomized data -> long term being able to scrape or get the apropriate data from the db (if saved)
                    Treatments = _treatmentService.GetRandomDummyTreatments()
                }).ToList();

                // convert List<Hairdresser> to List<HairdresserWithTreatmentDTO> and get treatments + prices           
                return Ok(new SearchDTO
                {
                    coordinates = coordinats,
                    hairdressers = hairdressersWithTreatmentsDTOs
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, "An unexpected error occurred."); //internal server error
            }
        }

        // Add hairdressers to DB
        [HttpPost]
        public async Task<ActionResult> AddHairdressers([FromBody] HairdresserAddDTO addDTO)
        {
            // validation of input (addDTO)
            if(!ModelState.IsValid) return BadRequest(ModelState);

            else
            {
                // convert adress to coordinats
                CoordinatesDTO coordinats = await Coordinats(addDTO.Address);

                // create hairdresser object
                var hairdresser = new Hairdresser
                {
                    SalonName = addDTO.SalonName,
                    Website = addDTO.Website,
                    Lat = double.Parse(coordinats.Lat, CultureInfo.InvariantCulture), // without try - missing som error handling 
                    Lng = double.Parse(coordinats.Lng, CultureInfo.InvariantCulture)
                };

                // send hairdresserobjekt to DB
                _context.Hairdressers.Add(hairdresser); // input hairdresser to local DbContext memory
                await _context.SaveChangesAsync(); // sending changes to DB

                // respons to client "created"
                return StatusCode(201);
            }
        }
    }
}
