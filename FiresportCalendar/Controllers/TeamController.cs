using FiresportCalendar.Models;
using FiresportCalendar.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text;

namespace FiresportCalendar.Controllers
{
    [Authorize(Roles = "Member")]
    public class TeamController : Controller
    {
        private readonly ITeamService _teamService;
        private readonly IRaceService _raceService;
        private readonly ITeamRaceService _teamRaceService;
        private readonly IPersonService _personService;
        private readonly ILeagueService _leagueService;
        private readonly ICalendarService _calendarService;

        public TeamController(
            ITeamService teamService,
            IRaceService raceService,
            ITeamRaceService teamRaceService,
            IPersonService personService,
            ILeagueService leagueService,
            ICalendarService calendarService)
        {
            _teamService = teamService;
            _raceService = raceService;
            _teamRaceService = teamRaceService;
            _personService = personService;
            _leagueService = leagueService;
            _calendarService = calendarService;
        }

        // GET: Teams
        [Authorize(Roles="Admin")]
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _teamService.GetAllAsync());
        }

        // GET: Teams/Create
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Teams/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Team team)
        {
            if (ModelState.IsValid)
            {
                await _teamService.AddAsync(team);
                return RedirectToAction(nameof(Index));
            }
            return View(team);
        }
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddMember(int teamId, string personId)
        {
            if (await _teamService.AddMemberAsync(teamId, personId))
                return RedirectToAction("Edit", new { id = teamId });
            else
                return RedirectToAction("Error", "Home");
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveMember(int teamId, string personId)
        {
            if (await _teamService.RemoveMemberAsync(teamId, personId))
                return RedirectToAction("Edit", new { id = teamId });
            else
                return RedirectToAction("Error", "Home");
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddLeague(int teamId, int leagueId)
        {
            if (await _teamService.AddLeagueAsync(teamId, leagueId))
            {
                await _teamService.AddUpcomingLeagueRacesAsync(teamId, leagueId);
                
                return RedirectToAction("Edit", new { id = teamId });
            }
            else
                return RedirectToAction("Error", "Home");
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveLeague(int teamId, int leagueId)
        {
            if (await _teamService.RemoveLeagueAsync(teamId, leagueId))
            {
                await _teamService.RemoveUpcomingLeagueRacesAsync(teamId: teamId, leagueId: leagueId);
                
                return RedirectToAction("Edit", new { id = teamId });
            }
            else
                return RedirectToAction("Error", "Home");
        }
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddRace(int teamId, int raceId)
        {
            if (await _teamService.AddRaceAsync(teamId, raceId))
                return RedirectToAction("Edit", new { id = teamId });
            else
                return RedirectToAction("Error", "Home");
        }
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveRace(int teamId, int raceId)
        {
            if (await _teamService.RemoveRaceAsync(teamId, raceId))
                return RedirectToAction("Edit", new { id = teamId });
            else
                return RedirectToAction("Error", "Home");
        }

        // GET: Teams/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {

            var team = await _teamService.GetByIdAsync(id);
            if (team == null)
            {
                return NotFound();
            }

            team.TeamRaces = team.TeamRaces.OrderBy(tr => tr.Race.DateTime).ToList();

            var model = new TeamEditViewModel();
            model.Team = team;
            model.AllPeople = await _personService.GetAllAsync();
            model.NonMembers = model.AllPeople.Where(p => !team.People.Contains(p)).ToList();
            model.NonTeamLeagues = (await _leagueService.GetAllAsync()).Where(l => !team.Leagues.Contains(l)).ToList();
            model.NonTeamRaces = (await _raceService.GetAllUpcomingRacesAsync()).Where(r => !team.TeamRaces.Select(tr => tr.RaceId).Contains(r.Id)).ToList();

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Detail (int id)
        {
            Team? team = await _teamService.GetByIdAsync(id);

            if (team == null)
                return NotFound();
            
            team.TeamRaces = team.TeamRaces.Where(tr => !tr.Race.Timer) // TO REFACTOR - Timer nyní slouží jako trénink
                .OrderBy(tr => tr.Race.DateTime).ToList();
            

            return View(team);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetRacePositions([FromForm] int teamId, [FromForm] int raceId, [FromForm] string kos, [FromForm] string spoj, [FromForm] string stroj, [FromForm] string becka, [FromForm] string rozdel, [FromForm] string lp, [FromForm] string pp)
        {
            await _teamRaceService.SetPeopleAsync(teamId: teamId, raceId: raceId, kos: kos, spoj: spoj, stroj: stroj, becka: becka, rozdel: rozdel, lp: lp, pp: pp);
            
            return RedirectToAction("Edit", new { id = teamId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmRace(int teamId, int raceId, int positionId)
        {
            var personId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            try
            {
                if (personId != null && await _teamService.IsMember(teamId, personId))
                    if (!await _teamRaceService.AddPersonAsync(teamId, raceId, positionId, personId))
                        return BadRequest("Tuto pozici už potvrdil někdo jiný.");
            }
            catch (Exception ex)
            {
                return BadRequest("Došlo k chybě na serveru.\nZkuste akci opakovat, případně se obraťte na administrátora.");
            }
            return Ok();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task DeclineRace(int teamId, int raceId, int positionId)
        {
            var personId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (personId != null && await _teamService.IsMember(teamId, personId))
                await _teamRaceService.RemovePersonAsync(teamId, raceId, positionId, personId);
        }

        [HttpGet]
        public async Task<IActionResult> TimerRaces()
        {
            var races = await _raceService.GetTimerRacesAsync();
            foreach (var race in races) {
                if (race.LeagueId.HasValue)
                    race.League = await _leagueService.GetByIdAsync(race.LeagueId.Value);
            }
            return View(races);
        }


        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            await _teamService.ToggleActiveAsync(id);

            return RedirectToAction("Index", id);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExportRaces(List<int> raceIds)
        {
            try
            {
                var races = await _raceService.GetByIdsAsync(raceIds);
                var calendar = _calendarService.Export(races);

                var bytes = Encoding.UTF8.GetBytes(calendar);
                return File(bytes, "text/calendar", "races.ics");

            }
            catch (Exception e)
            {
                return BadRequest("Nepodařilo se exportovat závody.");
            }
        }

        // POST: Teams/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            await _teamService.DeleteByIdAsync(id);

            return RedirectToAction(nameof(Index));
        }
    }
}
