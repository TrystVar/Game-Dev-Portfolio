// Bayer-dithered background gradient: densest at the top of the page, fading to nothing at the bottom.
// Decorative only. Draws once per size change; no animation.
(function () {
  var canvas = document.querySelector(".dither-bg");
  if (!canvas || !canvas.getContext) return;

  function bayer(n) {
    if (n === 1) return [[0]];
    var b = bayer(n / 2), m = b.length, o = [], y, x;
    for (y = 0; y < 2 * m; y++) o.push([]);
    for (y = 0; y < m; y++) {
      for (x = 0; x < m; x++) {
        o[y][x] = 4 * b[y][x];
        o[y][x + m] = 4 * b[y][x] + 2;
        o[y + m][x] = 4 * b[y][x] + 3;
        o[y + m][x + m] = 4 * b[y][x] + 1;
      }
    }
    return o;
  }

  var M = bayer(8);
  var MAX = 0.75; // share of cells lit at the very top

  function draw() {
    var style = getComputedStyle(document.documentElement);
    var cell = parseFloat(style.getPropertyValue("--dither-cell")) || 3;
    var color = style.getPropertyValue("--bg-dither").trim() || "#2a4d5e";
    var w = Math.ceil(document.body.clientWidth / cell);
    var h = Math.ceil(document.body.scrollHeight / cell);
    canvas.width = w;
    canvas.height = h;
    var g = canvas.getContext("2d");
    g.fillStyle = color;
    for (var y = 0; y < h; y++) {
      var t = Math.pow(1 - y / h, 1.3) * MAX;
      for (var x = 0; x < w; x++) {
        if ((M[y % 8][x % 8] + 0.5) / 64 < t) g.fillRect(x, y, 1, 1);
      }
    }
  }

  draw();
  if (window.ResizeObserver) new ResizeObserver(draw).observe(document.body);
  else addEventListener("resize", draw);
})();
