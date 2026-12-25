// Small line chart drawn with SVG. It has one series, one limit line and a hover tooltip.

function svg(tag, attributes, text) {
  const node = document.createElementNS("http://www.w3.org/2000/svg", tag);
  for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
  if (text !== undefined) node.textContent = text;
  return node;
}

// options: { min, max, ticks, unit, limit, limitLabel, labelBelow }
// points: [{ time: Date, value: number }], oldest first
function drawChart(container, points, options) {
  container.className = "chart";
  container.replaceChildren();

  if (points.length < 2) {
    const message = document.createElement("p");
    message.className = "empty";
    message.textContent = "The chart appears after two readings.";
    container.append(message);
    return;
  }

  const width = container.clientWidth;
  const height = container.clientHeight;
  const area = { left: 34, right: width - 8, top: 14, bottom: height - 24 };
  const first = points[0].time.getTime();
  const last = points.at(-1).time.getTime();

  const x = time => area.left + (time - first) / Math.max(1, last - first) * (area.right - area.left);
  const y = value => {
    const inside = Math.min(options.max, Math.max(options.min, value));
    return area.bottom - (inside - options.min) / (options.max - options.min) * (area.bottom - area.top);
  };

  const root = svg("svg", { viewBox: `0 0 ${width} ${height}`, "aria-hidden": "true" });

  for (const tick of options.ticks) {
    root.append(
      svg("line", { class: "grid", x1: area.left, x2: area.right, y1: y(tick), y2: y(tick) }),
      svg("text", { x: area.left - 6, y: y(tick) + 4, "text-anchor": "end" }, tick));
  }

  root.append(
    svg("text", { x: area.left, y: height - 5 }, points[0].time.toLocaleTimeString()),
    svg("text", { x: area.right, y: height - 5, "text-anchor": "end" }, points.at(-1).time.toLocaleTimeString()),
    svg("line", { class: "limit", x1: area.left, x2: area.right, y1: y(options.limit), y2: y(options.limit) }),
    svg("text", { x: area.right, y: y(options.limit) + (options.labelBelow ? 14 : -5), "text-anchor": "end" }, options.limitLabel),
    svg("polyline", { class: "series", points: points.map(p => `${x(p.time)},${y(p.value)}`).join(" ") }));

  const cursor = svg("line", { class: "cursor", y1: area.top, y2: area.bottom, visibility: "hidden" });
  const dot = svg("circle", { class: "dot", r: 5, visibility: "hidden" });
  root.append(cursor, dot);

  const tip = document.createElement("div");
  tip.className = "tip";
  tip.hidden = true;
  container.append(root, tip);

  root.addEventListener("pointermove", event => {
    const mouse = event.clientX - root.getBoundingClientRect().left;
    const near = points.reduce((best, p) =>
      Math.abs(x(p.time) - mouse) < Math.abs(x(best.time) - mouse) ? p : best);
    const px = x(near.time);

    cursor.setAttribute("x1", px);
    cursor.setAttribute("x2", px);
    dot.setAttribute("cx", px);
    dot.setAttribute("cy", y(near.value));
    cursor.setAttribute("visibility", "visible");
    dot.setAttribute("visibility", "visible");
    tip.hidden = false;
    tip.textContent = `${near.value.toFixed(1)}${options.unit} at ${near.time.toLocaleTimeString()}`;
    tip.style.left = `${Math.max(0, Math.min(px + 10, width - tip.offsetWidth))}px`;
  });

  root.addEventListener("pointerleave", () => {
    cursor.setAttribute("visibility", "hidden");
    dot.setAttribute("visibility", "hidden");
    tip.hidden = true;
  });
}
