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

function initPreview() {
  const form = document.getElementById("planner");
  const message = document.getElementById("diagnostics");
  const button = document.getElementById("plan-route");
  const edit = document.getElementById("edit");
  const mobile = window.matchMedia("(max-width: 760px)");

  let controller;

  profilePanel.hidden = !window.Chart;

  function showMessage(key, value = "") {
    message.dataset.text = key;
    message.dataset.value = value;
    translateText(message);
    message.hidden = false;

    if (mobile.matches) {
      message.scrollIntoView({ block: "nearest" });
    }
  }

  function showRouteError(result) {
    const {
      errorCode,
      minPossibleTimeMinutes,
      minRequiredDifficultyThreshold,
    } = result;

    if (errorCode === "INVALID_REQUEST") {
      showMessage("invalidRequest");
    } else if (
      errorCode === "TIME_LIMIT_EXCEEDED" &&
      minPossibleTimeMinutes != null
    ) {
      showMessage("timeExceeded", Math.ceil(minPossibleTimeMinutes));
    } else if (
      errorCode === "DIFFICULTY_EXCEEDED" &&
      minRequiredDifficultyThreshold != null
    ) {
      const difficulty = Math.ceil(minRequiredDifficultyThreshold * 2) / 2;
      showMessage("difficultyExceeded", difficulty);
    } else {
      showMessage("noRoute");
    }
  }

  function showPlanner() {
    controller?.abort();

    clearProfilePosition();
    routeLine.remove();

    results.hidden = true;
    message.hidden = true;

    document.body.classList.remove("show-result");

    map.invalidateSize({ pan: false });
  }

  form.addEventListener("submit", async (event) => {
    event.preventDefault();

    if (button.disabled) return;

    const request = getRouteRequest();

    if (request.startNodeId === request.endNodeId) {
      showWaypointHint("sameEndpoints");
      pointFields.end.focus();
      return;
    }

    showPlanner();

    controller = new AbortController();
    button.disabled = true;
    showMessage("planning");

    try {
      const result = await planRoute(request, controller.signal);

      if (!result.isSuccess) {
        showRouteError(result);
        return;
      }

      const points = renderResults(result);

      showMessage(useMocks ? "demo" : "routeReady");

      if (mobile.matches) {
        document.body.classList.add("show-result");
        edit.focus({ preventScroll: true });
        window.scrollTo(0, 0);
      }

      if (window.Chart) {
        renderElevation(points);
      }

      renderRoute(map, result.pathNodes, mobile.matches);
    } catch (error) {
      if (error.name === "AbortError") return;

      showPlanner();

      console.error(error);
      showMessage("routeFailed");
    } finally {
      controller = null;
      button.disabled = false;
    }
  });

  form.addEventListener("reset", () => {
    document.getElementById("waypoints").open = false;
    showPlanner();
  });

  form.addEventListener("input", showPlanner);

  profilePanel.addEventListener("toggle", () => {
    if (results.hidden || !map.hasLayer(routeLine)) return;

    if (!profilePanel.open) clearProfilePosition();
    fitRoute(map, mobile.matches);
  });

  edit.addEventListener("click", () => {
    showPlanner();
    document.getElementById("start-point").focus({ preventScroll: true });
  });

  mobile.addEventListener("change", () => {
    if (!controller) showPlanner();
  });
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
