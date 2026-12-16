// Botón "Detectar Hardware de este PC" en Desktop/Create.cshtml. Vanilla, sin librerías — patrón
// fetch + antiforgery igual que cargo-quick-add.js. Flujo: POST /HardwareCapture/Iniciar (token)
// -> abre gestorequipos-hw://token=X en un iframe oculto (dispara el agente local si está
// instalado en ESTA pc; el esquema se registra por máquina, no por usuario/sesión — si no está
// instalado aquí, el iframe falla solo, sin tumbar la página ni perder el formulario) -> polling
// GET /HardwareCapture/Resultado hasta "Listo" -> aplica valores ya resueltos a los selects
// existentes (sin tocar _ProcessorDiskFieldsScriptsPartial.cshtml ni
// _DesktopTypeFieldsScriptsPartial.cshtml, solo set value + dispatchEvent('change') en la
// secuencia correcta de cascada) -> nunca hace submit, el técnico siempre confirma "Guardar".
(function () {
    var wrapper = document.querySelector('[data-hw-detect]');
    if (!wrapper) {
        return;
    }

    var btn = wrapper.querySelector('[data-hw-detect-btn]');
    var statusEl = wrapper.querySelector('[data-hw-detect-status]');
    var tokenInput = wrapper.querySelector('input[name="__RequestVerificationToken"]');
    var quickAddWrapper = wrapper.querySelector('[data-hw-detect-quickadd]');
    var quickAddLabel = wrapper.querySelector('[data-hw-detect-quickadd-label]');
    var quickAddBtn = wrapper.querySelector('[data-hw-detect-quickadd-btn]');

    if (!btn || !statusEl || !tokenInput) {
        return;
    }

    var POLL_INTERVAL_MS = 2000;
    var INSTALL_HINT_MS = 5000;
    var TIMEOUT_MS = 60000;
    var currentToken = null;

    // El esquema gestorequipos-hw:// solo esta registrado en el SO de la PC donde se instalo
    // el conector (HKCU, por maquina). Si se intenta abrir con window.location.href en una PC
    // sin el conector, el navegador responde ERR_UNKNOWN_URL_SCHEME reemplazando la pagina
    // completa -> se pierde el formulario sin que nunca haya habido submit. Un iframe oculto
    // contiene esa falla: si el esquema no existe, solo falla el iframe, la pagina y el
    // polling siguen intactos y el usuario sigue viendo los mensajes de estado normales.
    function tryOpenProtocol(url) {
        var iframe = document.createElement('iframe');
        iframe.style.display = 'none';
        iframe.src = url;
        document.body.appendChild(iframe);
        setTimeout(function () {
            if (iframe.parentNode) {
                iframe.parentNode.removeChild(iframe);
            }
        }, 1000);
    }

    function setValueAndDispatch(select, value) {
        if (!select || value === null || value === undefined || value === '') {
            return false;
        }

        var hasOption = Array.prototype.some.call(select.options, function (opt) { return opt.value === String(value); });
        if (!hasOption) {
            return false;
        }

        select.value = String(value);
        select.dispatchEvent(new Event('change'));
        return true;
    }

    function setValue(el, value) {
        if (!el || value === null || value === undefined || value === '') {
            return false;
        }

        if (el.tagName === 'SELECT') {
            var hasOption = Array.prototype.some.call(el.options, function (opt) { return opt.value === String(value); });
            if (!hasOption) {
                return false;
            }
        }

        el.value = String(value);
        return true;
    }

    function showQuickAdd(brand, model) {
        if (!quickAddWrapper || !quickAddLabel || !quickAddBtn) {
            return;
        }

        quickAddLabel.textContent = 'No encontramos "' + brand + ' ' + model + '" en el catálogo.';
        quickAddBtn.dataset.brand = brand;
        quickAddBtn.dataset.model = model;
        quickAddWrapper.classList.remove('d-none');
    }

    function hideQuickAdd() {
        if (quickAddWrapper) {
            quickAddWrapper.classList.add('d-none');
        }
    }

    function applyResult(result) {
        setValue(document.getElementById('NameDesktop'), result.nameDesktop);
        setValue(document.getElementById('SerialNumber'), result.serial);

        setValueAndDispatch(document.getElementById('processorBrandSelect'), result.processorBrand);
        setValueAndDispatch(document.getElementById('processorFamilySelect'), result.processorFamily);
        setValueAndDispatch(document.getElementById('processorSeriesSelect'), result.processorSeries);
        setValue(document.getElementById('processorGenSelect'), result.processorGen);

        setValue(document.getElementById('DiskType'), result.diskType);
        setValue(document.getElementById('DiskCapacity'), result.diskCapacity);

        var desktopTypeApplied = setValueAndDispatch(document.getElementById('desktopTypeBrandFilter'), result.desktopTypeBrand)
            && setValue(document.getElementById('desktopTypeModelSelect'), result.desktopTypeId);

        if (!desktopTypeApplied && result.suggestedDesktopTypeBrand && result.suggestedDesktopTypeModel) {
            showQuickAdd(result.suggestedDesktopTypeBrand, result.suggestedDesktopTypeModel);
        } else {
            hideQuickAdd();
        }

        setValue(document.getElementById('OSVersionId'), result.osVersionId);
        setValue(document.getElementById('RamId'), result.ramId);
        setValue(document.getElementById('RamType'), result.ramType);

        var statusText = result.fieldsMatchedCount + ' de ' + result.fieldsTotalCount +
            ' campos completados automáticamente — revisa el resto antes de guardar.';

        if (result.remoteIPAddress) {
            setValueAndDispatch(document.getElementById('remoteSelection'), 'new');
            setValueAndDispatch(document.getElementById('newRemoteConnectionType'), 'EscritorioRemotoWindows');
            setValue(document.getElementById('NewRemoteIPAddress'), result.remoteIPAddress);
            setValue(document.getElementById('NewRemotePort'), '3389');
            statusText += ' Se detectó IP fija (' + result.remoteIPAddress + ') — se prellenó un acceso remoto RDP, completa usuario y clave.';
        }

        statusEl.textContent = statusText;
        statusEl.className = 'mt-2 small text-success';
    }

    function poll(token, elapsedMs, installHintShown) {
        fetch('/HardwareCapture/Resultado?token=' + encodeURIComponent(token))
            .then(function (response) { return response.json(); })
            .then(function (result) {
                if (result.status === 'Listo') {
                    applyResult(result);
                    btn.disabled = false;
                    return;
                }

                if (result.status === 'Expirado' || result.status === 'NoEncontrado') {
                    statusEl.textContent = 'La detección expiró. Pulsa el botón de nuevo.';
                    statusEl.className = 'mt-2 small text-danger';
                    btn.disabled = false;
                    return;
                }

                if (elapsedMs >= TIMEOUT_MS) {
                    statusEl.textContent = 'No se recibió respuesta del conector. Verifica que esté instalado en este equipo e inténtalo de nuevo.';
                    statusEl.className = 'mt-2 small text-danger';
                    btn.disabled = false;
                    return;
                }

                if (!installHintShown && elapsedMs >= INSTALL_HINT_MS) {
                    statusEl.textContent = '¿No instalaste el conector en este equipo? Usa el enlace de descarga de arriba.';
                    installHintShown = true;
                }

                setTimeout(function () { poll(token, elapsedMs + POLL_INTERVAL_MS, installHintShown); }, POLL_INTERVAL_MS);
            })
            .catch(function () {
                statusEl.textContent = 'No se pudo consultar el resultado. Intenta de nuevo.';
                statusEl.className = 'mt-2 small text-danger';
                btn.disabled = false;
            });
    }

    btn.addEventListener('click', function () {
        btn.disabled = true;
        hideQuickAdd();
        statusEl.className = 'mt-2 small text-muted';
        statusEl.textContent = 'Esperando datos del equipo...';

        var body = new URLSearchParams();
        body.append('__RequestVerificationToken', tokenInput.value);

        fetch('/HardwareCapture/Iniciar', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: body.toString()
        })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('No se pudo iniciar la detección.');
                }
                return response.json();
            })
            .then(function (data) {
                currentToken = data.token;
                tryOpenProtocol('gestorequipos-hw://token=' + data.token);
                setTimeout(function () { poll(data.token, 0, false); }, POLL_INTERVAL_MS);
            })
            .catch(function () {
                statusEl.textContent = 'No se pudo iniciar la detección. Intenta de nuevo.';
                statusEl.className = 'mt-2 small text-danger';
                btn.disabled = false;
            });
    });

    if (quickAddBtn) {
        quickAddBtn.addEventListener('click', function () {
            if (!currentToken) {
                return;
            }

            quickAddBtn.disabled = true;

            var body = new URLSearchParams();
            body.append('token', currentToken);
            body.append('__RequestVerificationToken', tokenInput.value);

            fetch('/HardwareCapture/CrearTipoEquipo', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: body.toString()
            })
                .then(function (response) {
                    if (!response.ok) {
                        return response.text().then(function (text) {
                            throw new Error(text || 'No se pudo agregar el tipo de equipo.');
                        });
                    }
                    return response.json();
                })
                .then(function (data) {
                    var brandFilter = document.getElementById('desktopTypeBrandFilter');
                    var modelSelect = document.getElementById('desktopTypeModelSelect');

                    if (brandFilter && !Array.prototype.some.call(brandFilter.options, function (opt) { return opt.value === data.brand; })) {
                        var brandOption = document.createElement('option');
                        brandOption.value = data.brand;
                        brandOption.textContent = data.brand;
                        brandFilter.appendChild(brandOption);
                    }

                    if (modelSelect) {
                        var modelOption = document.createElement('option');
                        modelOption.value = data.desktopTypeId;
                        modelOption.dataset.brand = data.brand;
                        modelOption.textContent = data.model;
                        modelSelect.appendChild(modelOption);
                    }

                    setValueAndDispatch(brandFilter, data.brand);
                    setValue(modelSelect, data.desktopTypeId);
                    hideQuickAdd();
                })
                .catch(function (err) {
                    if (quickAddLabel) {
                        quickAddLabel.textContent = err.message;
                    }
                })
                .finally(function () {
                    quickAddBtn.disabled = false;
                });
        });
    }
})();
