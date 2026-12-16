// Convierte cualquier <select data-searchable-select> en un combobox con barra de busqueda
// por aproximacion (sin tildes, sin importar mayusculas/minusculas) sobre sus <option>, sin
// depender de una libreria externa (mismo criterio que signature-capture.js: necesidad acotada,
// no amerita vendorizar algo como choices.js/select2). El <select> original se mantiene oculto
// en el DOM para que asp-for, model binding y validacion sigan funcionando sin cambios.
(function () {
    var ACCENTS = { 'a': 'áàä', 'e': 'éèë', 'i': 'íìï', 'o': 'óòö', 'u': 'úùü', 'n': 'ñ' };

    function normalize(text) {
        var result = (text || '').toString().toLowerCase().trim();
        Object.keys(ACCENTS).forEach(function (plain) {
            ACCENTS[plain].split('').forEach(function (accented) {
                result = result.split(accented).join(plain);
            });
        });
        return result;
    }

    function enhance(select) {
        if (select.dataset.searchableSelectReady === 'true') return;
        select.dataset.searchableSelectReady = 'true';

        var options = Array.prototype.slice.call(select.options).filter(function (o) { return o.value !== ''; });
        var placeholderOption = Array.prototype.slice.call(select.options).find(function (o) { return o.value === ''; });
        var placeholderText = placeholderOption ? placeholderOption.textContent : 'Buscar...';

        var wrapper = document.createElement('div');
        wrapper.className = 'searchable-select position-relative';
        if (select.getAttribute('style')) wrapper.setAttribute('style', select.getAttribute('style'));

        var extraClasses = (select.className || '').split(/\s+/).filter(function (c) {
            return c && c !== 'form-select' && c !== 'form-control';
        });
        var input = document.createElement('input');
        input.type = 'text';
        input.className = ['form-control'].concat(extraClasses).join(' ');
        input.autocomplete = 'off';
        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-expanded', 'false');
        input.setAttribute('placeholder', placeholderText);

        var menu = document.createElement('div');
        menu.className = 'list-group searchable-select-menu position-absolute w-100 d-none';
        menu.setAttribute('role', 'listbox');

        select.parentNode.insertBefore(wrapper, select);
        wrapper.appendChild(input);
        wrapper.appendChild(menu);
        wrapper.appendChild(select);
        select.classList.add('searchable-select-source');
        select.setAttribute('aria-hidden', 'true');
        select.tabIndex = -1;

        var highlightedIndex = -1;
        var visibleOptions = [];

        function getSelectedText() {
            var selected = options.find(function (o) { return o.value === select.value; });
            return selected ? selected.textContent : '';
        }

        function syncInputFromSelect() {
            input.value = getSelectedText();
        }

        function renderMenu(filterText) {
            var needle = normalize(filterText);
            visibleOptions = needle
                ? options.filter(function (o) { return normalize(o.textContent).indexOf(needle) !== -1; })
                : options.slice();

            menu.innerHTML = '';
            if (visibleOptions.length === 0) {
                var empty = document.createElement('div');
                empty.className = 'list-group-item text-muted';
                empty.textContent = 'Sin resultados';
                menu.appendChild(empty);
            } else {
                visibleOptions.forEach(function (o) {
                    var item = document.createElement('button');
                    item.type = 'button';
                    item.className = 'list-group-item list-group-item-action';
                    item.textContent = o.textContent;
                    item.dataset.value = o.value;
                    if (o.value === select.value) item.classList.add('active');
                    item.addEventListener('mousedown', function (e) {
                        e.preventDefault();
                        selectOption(o);
                    });
                    menu.appendChild(item);
                });
            }
            highlightedIndex = -1;
        }

        function selectOption(option) {
            select.value = option.value;
            input.value = option.textContent;
            select.dispatchEvent(new Event('change', { bubbles: true }));
            closeMenu();
        }

        function openMenu() {
            renderMenu(input.value === getSelectedText() ? '' : input.value);
            menu.classList.remove('d-none');
            input.setAttribute('aria-expanded', 'true');
        }

        function closeMenu() {
            menu.classList.add('d-none');
            input.setAttribute('aria-expanded', 'false');
            syncInputFromSelect();
        }

        function highlight(index) {
            var items = menu.querySelectorAll('.list-group-item-action');
            items.forEach(function (el) { el.classList.remove('searchable-select-highlight'); });
            if (index >= 0 && index < items.length) {
                items[index].classList.add('searchable-select-highlight');
                items[index].scrollIntoView({ block: 'nearest' });
            }
            highlightedIndex = index;
        }

        input.addEventListener('focus', function () {
            input.select();
            openMenu();
        });

        input.addEventListener('input', function () {
            renderMenu(input.value);
            menu.classList.remove('d-none');
            input.setAttribute('aria-expanded', 'true');
        });

        input.addEventListener('keydown', function (e) {
            if (menu.classList.contains('d-none') && (e.key === 'ArrowDown' || e.key === 'ArrowUp')) {
                openMenu();
                return;
            }
            if (e.key === 'ArrowDown') {
                e.preventDefault();
                highlight(Math.min(highlightedIndex + 1, visibleOptions.length - 1));
            } else if (e.key === 'ArrowUp') {
                e.preventDefault();
                highlight(Math.max(highlightedIndex - 1, 0));
            } else if (e.key === 'Enter') {
                e.preventDefault();
                if (highlightedIndex >= 0 && visibleOptions[highlightedIndex]) {
                    selectOption(visibleOptions[highlightedIndex]);
                }
            } else if (e.key === 'Escape') {
                closeMenu();
            }
        });

        document.addEventListener('click', function (e) {
            if (!wrapper.contains(e.target)) closeMenu();
        });

        syncInputFromSelect();
    }

    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('select[data-searchable-select]').forEach(enhance);
    });
})();
