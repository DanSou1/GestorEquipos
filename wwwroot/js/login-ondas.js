// Fondo interactivo del login principal: una grilla tenue de nodos (los equipos) sobre la
// que el cursor genera ondas concentricas, como tocar agua — conecta el negocio de EXRO
// (tratamiento de aguas) con la idea de "red de equipos". Deliberadamente sin libreria externa,
// mismo criterio que signature-capture.js/cargo-quick-add.js.
(function () {
    "use strict";

    var canvas = document.getElementById("login-ondas-canvas");
    if (!canvas) {
        return;
    }

    var ctx = canvas.getContext("2d");
    var reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    var W = 0, H = 0, DPR = Math.min(window.devicePixelRatio || 1, 2);
    var mouse = { x: -9999, y: -9999, active: false };
    var gridPts = [];
    var ripples = [];
    var t = 0;
    var lastRippleT = 0;

    function resize() {
        W = window.innerWidth;
        H = window.innerHeight;
        canvas.width = W * DPR;
        canvas.height = H * DPR;
        ctx.setTransform(DPR, 0, 0, DPR, 0, 0);
        buildGrid();
    }

    function buildGrid() {
        gridPts = [];
        var gap = 46;
        for (var x = gap / 2; x < W; x += gap) {
            for (var y = gap / 2; y < H; y += gap) {
                gridPts.push({ x: x, y: y, baseR: 1.3 });
            }
        }
    }

    function onMove(clientX, clientY) {
        mouse.x = clientX;
        mouse.y = clientY;
        mouse.active = true;
    }

    window.addEventListener("pointermove", function (e) { onMove(e.clientX, e.clientY); });
    window.addEventListener("pointerleave", function () {
        mouse.active = false;
        mouse.x = -9999;
        mouse.y = -9999;
    });
    window.addEventListener("resize", resize);

    function draw(dt) {
        ctx.clearRect(0, 0, W, H);

        if (mouse.active && t - lastRippleT > 260) {
            ripples.push({ x: mouse.x, y: mouse.y, r: 0, life: 0 });
            lastRippleT = t;
        }

        ripples.forEach(function (rp) { rp.r += dt * 0.14; rp.life += dt; });
        ripples = ripples.filter(function (rp) { return rp.life < 1800; });

        gridPts.forEach(function (p) {
            var glow = 0;
            ripples.forEach(function (rp) {
                var d = Math.hypot(p.x - rp.x, p.y - rp.y);
                var band = Math.abs(d - rp.r);
                if (band < 26) {
                    glow = Math.max(glow, (1 - band / 26) * (1 - rp.life / 1800));
                }
            });
            if (mouse.active) {
                var dm = Math.hypot(p.x - mouse.x, p.y - mouse.y);
                if (dm < 120) {
                    glow = Math.max(glow, (1 - dm / 120) * 0.5);
                }
            }
            var alpha = 0.14 + glow * 0.8;
            var r = p.baseR + glow * 2.2;
            ctx.beginPath();
            ctx.fillStyle = glow > 0.05
                ? "rgba(" + (63 + glow * 100) + ",214,201," + alpha + ")"
                : "rgba(120,150,190," + alpha + ")";
            ctx.arc(p.x, p.y, r, 0, Math.PI * 2);
            ctx.fill();
        });

        ripples.forEach(function (rp) {
            var a = Math.max(0, 1 - rp.life / 1800) * 0.35;
            ctx.beginPath();
            ctx.strokeStyle = "rgba(127,228,218," + a + ")";
            ctx.lineWidth = 1.2;
            ctx.arc(rp.x, rp.y, rp.r, 0, Math.PI * 2);
            ctx.stroke();
        });
    }

    function frame(now) {
        var dt = Math.min(now - (frame._last || now), 48);
        frame._last = now;
        t += dt;
        draw(dt);
        if (!reduceMotion) {
            requestAnimationFrame(frame);
        }
    }

    resize();
    if (reduceMotion) {
        draw(16);
    } else {
        requestAnimationFrame(frame);
    }
})();
