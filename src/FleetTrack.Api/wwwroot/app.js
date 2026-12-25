const REFRESH_MS = 3000;
const $ = id => document.getElementById(id);

let selectedId = null;

async function api(path, options) {
  const response = await fetch(`/api${path}`, options);
  if (!response.ok) throw new Error(await readError(response));
  return response.status === 204 ? null : response.json();
}

// The API reports errors as ProblemDetails. Validation errors come grouped by field.
async function readError(response) {
  const problem = await response.json().catch(() => ({}));
  const fieldErrors = Object.values(problem.errors ?? {}).flat();
  return fieldErrors.join(" ") || problem.detail || `The server answered with error ${response.status}.`;
}

function post(path, body) {
  return api(path, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body)
  });
}

// Always uses textContent, so text typed by a user can never run as HTML.
function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

const hours = value => value.toLocaleString("en-US", { maximumFractionDigits: 0 });

async function refresh() {
  try {
    const machines = await api("/machines");
    if (!machines.some(m => m.id === selectedId)) selectedId = machines[0]?.id ?? null;

    const alertCount = machines.reduce((sum, m) => sum + m.openAlerts, 0);
    $("status").textContent = machines.length === 0
      ? "No machines yet. Add the first one."
      : `${machines.length} machines, ${alertCount} open ${alertCount === 1 ? "alert" : "alerts"}`;

    showList(machines);
    $("detail").hidden = selectedId === null;
    if (selectedId !== null) await showDetail(machines.find(m => m.id === selectedId));
  } catch (error) {
    $("status").textContent = `Could not update: ${error.message}`;
  }
}

function showList(machines) {
  const focusedId = document.activeElement?.dataset?.id;

  $("machines").replaceChildren(...machines.map(machine => {
    const button = element("button", "machine");
    button.type = "button";
    button.dataset.id = machine.id;
    if (machine.id === selectedId) button.setAttribute("aria-current", "true");
    button.append(
      element("b", "", machine.name),
      element("span", "flag", machine.openAlerts ? `▲ ${machine.openAlerts}` : ""),
      element("span", "small", `${machine.type}, ${hours(machine.engineHours)} h`));
    if (machine.openAlerts) button.children[1].setAttribute("aria-label", `${machine.openAlerts} open alerts`);
    button.addEventListener("click", () => {
      selectedId = machine.id;
      $("service-form").reset();
      $("service-form").querySelector(".error").textContent = "";
      refresh();
    });
    return button;
  }));

  // The list is rebuilt on each refresh, so give the focus back to keyboard users.
  if (focusedId) document.querySelector(`.machine[data-id="${focusedId}"]`)?.focus();
}

async function showDetail(machine) {
  const [readings, services, alerts] = await Promise.all([
    api(`/machines/${machine.id}/readings`),
    api(`/machines/${machine.id}/services`),
    api("/alerts")
  ]);
  if (machine.id !== selectedId) return; // Another machine was selected while this one loaded.

  $("name").textContent = machine.name;
  $("about").textContent = `${machine.type}, serial number ${machine.serialNumber}`;
  showMeter(machine.engineHours);

  $("alerts").replaceChildren(...alerts
    .filter(alert => alert.machineId === machine.id)
    .map(alert => element("li", "", `▲ ${alert.message}, since ${new Date(alert.createdAt).toLocaleTimeString()}`)));

  $("fuel-now").textContent = machine.fuelPercent === null ? "" : `${machine.fuelPercent.toFixed(0)}%`;
  $("temp-now").textContent = machine.coolantTempC === null ? "" : `${machine.coolantTempC.toFixed(0)} °C`;

  const series = field => readings.map(r => ({ time: new Date(r.recordedAt), value: r[field] }));
  drawChart($("fuel-chart"), series("fuelPercent"),
    { min: 0, max: 100, ticks: [0, 50, 100], unit: "%", limit: 15, limitLabel: "Low fuel, 15%", labelBelow: true });
  drawChart($("temp-chart"), series("coolantTempC"),
    { min: 60, max: 130, ticks: [60, 80, 100, 120], unit: " °C", limit: 105, limitLabel: "Too hot, 105 °C" });

  $("readings").replaceChildren(...readings.toReversed().map(r => {
    const row = element("tr");
    row.append(
      element("td", "", new Date(r.recordedAt).toLocaleTimeString()),
      element("td", "", r.engineHours.toFixed(2)),
      element("td", "", r.fuelPercent.toFixed(1)),
      element("td", "", r.coolantTempC.toFixed(1)));
    return row;
  }));

  const left = machine.hoursUntilService;
  const isDue = left <= 0;
  $("service-text").textContent = isDue
    ? `Service is due. ${hours(-left)} hours past the ${machine.serviceIntervalHours} hour interval.`
    : `Next service in ${hours(left)} hours. Interval is ${machine.serviceIntervalHours} hours.`;
  $("service-bar").value = Math.min(100, 100 - left / machine.serviceIntervalHours * 100);
  $("service-bar").classList.toggle("due", isDue);

  $("services").replaceChildren(...services.map(service => {
    const item = element("li", "", service.notes);
    const date = new Date(service.performedAt).toLocaleDateString();
    item.append(element("span", "", `${date} at ${hours(service.engineHours)} h`));
    return item;
  }));
}

function showMeter(engineHours) {
  const text = engineHours.toFixed(2).slice(0, -1); // Cut instead of rounding, like a real meter.
  $("meter").setAttribute("aria-label", `${text} engine hours`);
  $("meter").replaceChildren(...text.replace(".", "").padStart(6, "0").split("").map(d => element("i", "", d)));
}

// Sends a form, shows the error next to it, and blocks double clicks while it is saving.
function onSubmit(form, save) {
  form.addEventListener("submit", async event => {
    event.preventDefault();
    const button = form.querySelector("[type=submit]");
    const errorText = form.querySelector(".error");
    errorText.textContent = "";
    button.disabled = true;
    try {
      await save(Object.fromEntries(new FormData(form)));
      form.reset();
      await refresh();
    } catch (error) {
      errorText.textContent = error.message;
    } finally {
      button.disabled = false;
    }
  });
}

onSubmit($("service-form"), data => post(`/machines/${selectedId}/services`, data));

onSubmit($("add-form"), async data => {
  const machine = await post("/machines", {
    ...data,
    engineHours: Number(data.engineHours),
    lastServiceHours: Number(data.lastServiceHours),
    serviceIntervalHours: Number(data.serviceIntervalHours)
  });
  selectedId = machine.id;
  $("add-dialog").close();
});

$("open-add").addEventListener("click", () => $("add-dialog").showModal());
$("close-add").addEventListener("click", () => $("add-dialog").close());

async function keepRefreshing() {
  await refresh();
  setTimeout(keepRefreshing, REFRESH_MS);
}
keepRefreshing();
