function getPreference(key, options) {
  try {
    const value = localStorage.getItem("vitosha." + key);
    return options.includes(value) ? value : "auto";
  } catch {
    return "auto";
  }
}

function savePreference(key, value) {
  localStorage.setItem("vitosha." + key, value);
}

/* to do: replace handlers when planner connected */
function initPreview() {
  const form = document.getElementById("planner");
  const message = document.getElementById("diagnostics");
  const edit = document.getElementById("edit");
  const mobile = window.matchMedia("(max-width: 760px)");

  function showPlanner() {
    document.body.classList.remove("show-result");
    message.hidden = true;
  }

  form.addEventListener("submit", (event) => {
    event.preventDefault();

    const request = getRouteRequest();
    const isRoundTrip = request.startNodeId === request.endNodeId;

    if (isRoundTrip && request.mandatoryNodeIds.length === 0) {
      waypoints.open = true;

      showWaypointHint("roundTrip");
      pointFields.stop.focus();

      return;
    }

    console.log(JSON.stringify(request, null, 4));

    if (mobile.matches) {
      document.body.classList.add("show-result");
      edit.focus({ preventScroll: true });
      window.scrollTo(0, 0);
    } else {
      message.hidden = false;
    }
  });

  form.addEventListener("reset", () => {
    document.getElementById("waypoints").open = false;
    showPlanner();
  });

  form.addEventListener("input", showPlanner);

  edit.addEventListener("click", () => {
    showPlanner();
    document.getElementById("start-point").focus({ preventScroll: true });
  });

  mobile.addEventListener("change", showPlanner);
}

initLanguage();
initTheme();
initPreview();

const map = initMap();

async function loadPois() {
  try {
    const pois = await getPois();

    populateDropdowns(pois);

    const markers = renderPois(map, pois);

    initPointSelection(markers);
  } catch (error) {
    console.error(error);
  }
}

loadPois();
