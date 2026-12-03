// History chart (Supply/History/HistoryChart.razor): arrow keys, Home and End move between the points, handled in
// Blazor (ChartKeys). Blazor cannot cancel single keys, so this stops the browser from also scrolling the page.
// The points are SVG elements, not HTMLElements, hence the check on Element.
document.addEventListener('keydown', function (event) {
  var target = event.target;
  if (!(target instanceof Element) || !target.hasAttribute('data-chart-point')) {
    return;
  }

  if (event.altKey || event.ctrlKey || event.metaKey) {
    return;
  }

  var keys = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End'];
  if (keys.indexOf(event.key) >= 0) {
    event.preventDefault();
  }
});
