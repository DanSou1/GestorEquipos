// Grilla semanal del toggle opcional "agendar cita" en CasoTI/Create.cshtml. Vanilla, sin
// librerías — mismo estilo que cargo-quick-add.js: atributos data-* en vez de ids hardcodeados,
// para no acoplar este script a una sola instancia en la página. Lee disponibilidad vía
// /CitaTI/WeekAvailability (GET, sin antiforgery, sin casoId: el caso todavía no existe mientras
// se llena este formulario) y guarda el horario elegido en un input oculto; la cita se crea recién
// cuando se envía el formulario completo de creación del caso (CasoTIService.CreateAsync).
(function () {
    document.querySelectorAll('[data-caso-agendar]').forEach(function (wrapper) {
        var toggle = wrapper.querySelector('[data-caso-agendar-toggle]');
        var modalEl = wrapper.querySelector('[data-caso-agendar-modal]');
        var grid = wrapper.querySelector('[data-caso-agendar-grid]');
        var weekLabel = wrapper.querySelector('[data-caso-agendar-week-label]');
        var prevBtn = wrapper.querySelector('[data-caso-agendar-prev]');
        var nextBtn = wrapper.querySelector('[data-caso-agendar-next]');
        var confirmBtn = wrapper.querySelector('[data-caso-agendar-confirm]');
        var cancelBtn = wrapper.querySelector('[data-caso-agendar-cancel]');
        var hiddenInput = wrapper.querySelector('[data-caso-agendar-input]');
        var selectedWrapper = wrapper.querySelector('[data-caso-agendar-selected-wrapper]');
        var selectedLabel = wrapper.querySelector('[data-caso-agendar-selected-label]');

        if (!toggle || !modalEl || !grid || !hiddenInput || typeof bootstrap === 'undefined') {
            return;
        }

        var modal = new bootstrap.Modal(modalEl);
        var nextWeekToLoad = null;
        var prevWeekToLoad = null;
        var pendingFechaHora = null;

        function diaLabel(isoDate) {
            var dias = ['Dom', 'Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb'];
            var d = new Date(isoDate + 'T00:00:00');
            return dias[d.getDay()] + ' ' + isoDate.slice(8, 10) + '/' + isoDate.slice(5, 7);
        }

        function horaLabel(fechaHoraIso) {
            return fechaHoraIso.slice(11, 16);
        }

        function fechaHoraLabel(fechaHoraIso) {
            return diaLabel(fechaHoraIso.slice(0, 10)) + ' ' + horaLabel(fechaHoraIso);
        }

        function clearSelection() {
            pendingFechaHora = null;
            if (confirmBtn) {
                confirmBtn.disabled = true;
            }
        }

        function renderGrid(data) {
            weekLabel.textContent = data.weekStart + ' – ' + data.weekEnd;
            prevWeekToLoad = data.canGoToPrevWeek ? data.prevWeekStart : null;
            nextWeekToLoad = data.nextWeekStart;
            if (prevBtn) {
                prevBtn.disabled = !prevWeekToLoad;
            }

            var horas = [];
            data.dias.forEach(function (dia) {
                (dia.slots || []).forEach(function (slot) {
                    var h = horaLabel(slot.fechaHora);
                    if (horas.indexOf(h) === -1) {
                        horas.push(h);
                    }
                });
            });
            horas.sort();

            if (horas.length === 0) {
                grid.innerHTML = '<p class="text-muted mb-0">No hay horarios disponibles esta semana.</p>';
                return;
            }

            var html = '<div class="table-responsive"><table class="table table-bordered text-center align-middle mb-0">';
            html += '<thead><tr><th></th>';
            data.dias.forEach(function (dia) {
                html += '<th>' + diaLabel(dia.dia) + '</th>';
            });
            html += '</tr></thead><tbody>';

            horas.forEach(function (hora) {
                html += '<tr><th class="text-nowrap">' + hora + '</th>';
                data.dias.forEach(function (dia) {
                    var slot = (dia.slots || []).filter(function (s) { return horaLabel(s.fechaHora) === hora; })[0];
                    if (!slot) {
                        html += '<td class="bg-light"></td>';
                    } else if (!slot.disponible) {
                        html += '<td class="text-muted">Ocupado</td>';
                    } else {
                        html += '<td><button type="button" class="btn btn-sm btn-outline-primary" data-slot="' + slot.fechaHora + '">Disponible</button></td>';
                    }
                });
                html += '</tr>';
            });

            html += '</tbody></table></div>';
            grid.innerHTML = html;

            grid.querySelectorAll('button[data-slot]').forEach(function (btn) {
                btn.addEventListener('click', function () {
                    grid.querySelectorAll('button[data-slot]').forEach(function (b) {
                        b.classList.remove('btn-primary');
                        b.classList.add('btn-outline-primary');
                    });
                    btn.classList.remove('btn-outline-primary');
                    btn.classList.add('btn-primary');
                    pendingFechaHora = btn.getAttribute('data-slot');
                    confirmBtn.disabled = false;
                });
            });
        }

        function loadWeek(week) {
            grid.innerHTML = '<p class="text-muted mb-0">Cargando horarios…</p>';
            clearSelection();

            var url = '/CitaTI/WeekAvailability';
            if (week) {
                url += '?week=' + week;
            }

            fetch(url).then(function (response) {
                if (!response.ok) {
                    throw new Error('No se pudo cargar la disponibilidad.');
                }
                return response.json();
            }).then(function (data) {
                renderGrid(data);
            }).catch(function () {
                grid.innerHTML = '<p class="text-danger mb-0">No se pudo cargar la disponibilidad. Intenta de nuevo.</p>';
            });
        }

        toggle.addEventListener('change', function () {
            if (toggle.checked) {
                loadWeek(null);
                modal.show();
            } else {
                hiddenInput.value = '';
                if (selectedWrapper) {
                    selectedWrapper.classList.add('d-none');
                }
            }
        });

        if (prevBtn) {
            prevBtn.addEventListener('click', function () {
                if (prevWeekToLoad) {
                    loadWeek(prevWeekToLoad);
                }
            });
        }

        if (nextBtn) {
            nextBtn.addEventListener('click', function () {
                if (nextWeekToLoad) {
                    loadWeek(nextWeekToLoad);
                }
            });
        }

        confirmBtn.addEventListener('click', function () {
            if (!pendingFechaHora) {
                return;
            }

            hiddenInput.value = pendingFechaHora;
            if (selectedLabel) {
                selectedLabel.textContent = fechaHoraLabel(pendingFechaHora);
            }
            if (selectedWrapper) {
                selectedWrapper.classList.remove('d-none');
            }
            modal.hide();
        });

        if (cancelBtn) {
            cancelBtn.addEventListener('click', function () {
                // Si cancela sin haber confirmado nunca un horario, se desactiva el toggle —
                // mismo criterio que "si no activa el slider, el caso sigue el flujo normal".
                if (!hiddenInput.value) {
                    toggle.checked = false;
                }
            });
        }
    });
})();
