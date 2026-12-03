// Muestra el nombre del archivo elegido en el input de foto de CasoTI/Create con un botón "x"
// para quitarlo sin recargar la página (limpia el input nativamente, igual que si nunca se
// hubiera elegido nada). También valida el peso en el cliente (data-max-bytes en el input, debe
// coincidir con CasoTIService.MaxFotoUploadBytes) para avisar y rechazar antes de enviar — el
// servidor vuelve a validar esto mismo por si el JS se saltea. Vanilla JS, sin librerías — mismo
// criterio que signature-capture.js.
(function () {
    var input = document.getElementById('fotoInput');
    var wrapper = document.getElementById('fotoSeleccionadaWrapper');
    var nombreSpan = document.getElementById('fotoSeleccionadaNombre');
    var quitarBtn = document.getElementById('fotoQuitarBtn');
    var errorWrapper = document.getElementById('fotoErrorWrapper');
    var errorMensaje = document.getElementById('fotoErrorMensaje');

    if (!input || !wrapper || !nombreSpan || !quitarBtn || !errorWrapper || !errorMensaje) {
        return;
    }

    var maxBytes = parseInt(input.getAttribute('data-max-bytes'), 10) || (2 * 1024 * 1024);

    function formatMb(bytes) {
        return (bytes / (1024 * 1024)).toFixed(1).replace('.0', '');
    }

    function mostrarError(mensaje) {
        errorMensaje.textContent = mensaje;
        errorWrapper.classList.remove('d-none');
        wrapper.classList.add('d-none');
    }

    function ocultarError() {
        errorWrapper.classList.add('d-none');
    }

    input.addEventListener('change', function () {
        if (!input.files || input.files.length === 0) {
            ocultarError();
            wrapper.classList.add('d-none');
            return;
        }

        var archivo = input.files[0];

        if (archivo.size > maxBytes) {
            // Se limpia el input para que, aunque el usuario no note la advertencia, el
            // formulario no pueda enviarse con un archivo que de todas formas rechazaría el
            // servidor — "no lo podrá enviar" en vez de solo avisarle.
            input.value = '';
            mostrarError(
                'La foto pesa ' + formatMb(archivo.size) + ' MB y el máximo permitido es ' +
                formatMb(maxBytes) + ' MB. Selecciona una más liviana.'
            );
            return;
        }

        ocultarError();
        nombreSpan.textContent = archivo.name;
        wrapper.classList.remove('d-none');
    });

    quitarBtn.addEventListener('click', function () {
        input.value = '';
        wrapper.classList.add('d-none');
        ocultarError();
    });
})();
