using Dsw2026Tpi.Application.Dtos;
using Dsw2026Tpi.Application.Interfaces;
using Dsw2026Tpi.CrossCutting.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dsw2026Tpi.Api.Controllers;
[Route("api/availabilities")]
[Authorize]
public class AvailabilityController : AppController
{
   private readonly IAvailabilityService _service;

       public AvailabilityController(IAvailabilityService service)
       {
            _service = service;
       }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetAvailableSlots([FromQuery] Guid doctorId, [FromQuery] DateOnly date)
        {
            var slots = await _service.GetAvailableSlots(doctorId, date);
            return Ok(slots);
        }

        [HttpPost]
        [Authorize(Policy = Policies.AdminOrDoctorPolicy)]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Create([FromBody] AvailabilityModel.Request request)
        {
            var rules = await _service.Create(request);
            return StatusCode(StatusCodes.Status201Created, rules);
        }

        [HttpPut]
        [Authorize(Policy = Policies.AdminOrDoctorPolicy)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Update([FromBody] AvailabilityModel.Request request)
        {
            var rules = await _service.Update(request);
            return Ok(rules);
        }


        [HttpGet("doctor")]
        [Authorize(Policy = Policies.DoctorPolicy)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetByDoctor()
        {
            var availabilities = await _service.GetMyAvailabilitiesAsync();
            return Ok(availabilities);
        }
}
