// Calendario semanal de Sala Virtual (FullCalendar, vendorizado a mano en wwwroot/lib/fullcalendar)
// + copiar invitación + apertura automática del selector de fecha/hora. Sin Razor adentro —
// toda la data viaja por data-* attributes o se consulta vía fetch, mismo criterio que
// cargo-quick-add.js/signature-capture.js.
(function () {
    var calendarEl = document.getElementById('salaVirtualCalendar');
    if (calendarEl && window.FullCalendar) {
        var eventosUrl = calendarEl.getAttribute('data-eventos-url');

        // yyyy-MM-ddTHH:mm:ss SIN offset, a partir de un Date local del navegador — igual
        // criterio que FechaHoraInicio/ColombiaTime (hora local sin offset), para que desde/hasta
        // no se desalineen contra las columnas de la BD.
        function toLocalIso(date) {
            function pad(n) { return n < 10 ? '0' + n : '' + n; }
            return date.getFullYear() + '-' + pad(date.getMonth() + 1) + '-' + pad(date.getDate()) +
                'T' + pad(date.getHours()) + ':' + pad(date.getMinutes()) + ':' + pad(date.getSeconds());
        }

        var calendar = new FullCalendar.Calendar(calendarEl, {
            initialView: 'timeGridWeek',
            headerToolbar: { left: 'prev,next today', center: 'title', right: '' },
            hiddenDays: [0, 6],
            allDaySlot: false,
            locale: 'es',
            firstDay: 1,
            height: 'auto',
            validRange: { start: new Date() },
            events: function (fetchInfo, successCallback, failureCallback) {
                var url = eventosUrl + '?desde=' + encodeURIComponent(toLocalIso(fetchInfo.start)) +
                    '&hasta=' + encodeURIComponent(toLocalIso(fetchInfo.end));
                fetch(url)
                    .then(function (response) { return response.json(); })
                    .then(successCallback)
                    .catch(failureCallback);
            },
            eventDidMount: function (info) {
                info.el.title = info.event.title + ' — ' + info.event.extendedProps.creador;
            }
        });
        calendar.render();
    }

    // Copiar invitación — Clipboard API nativa, sin librería nueva.
    document.querySelectorAll('.btn-copiar-invitacion').forEach(function (btn) {
        var originalText = btn.textContent;
        btn.addEventListener('click', function () {
            if (!navigator.clipboard) {
                return;
            }
            navigator.clipboard.writeText(btn.getAttribute('data-invite')).then(function () {
                btn.textContent = '¡Copiado!';
                setTimeout(function () { btn.textContent = originalText; }, 2000);
            });
        });
    });

    // Abrir el selector nativo de fecha/hora automáticamente al enfocar el campo.
    var inicioInput = document.getElementById('fechaHoraInicioInput');
    if (inicioInput) {
        ['focus', 'click'].forEach(function (evt) {
            inicioInput.addEventListener(evt, function () {
                if (typeof inicioInput.showPicker === 'function') {
                    try { inicioInput.showPicker(); } catch (e) { /* no-op fallback */ }
                }
            });
        });
    }
})();
