(function () {
    'use strict';

    // Tab strips: keep the posted hidden field and the URL in sync with the open tab,
    // and flag tabs that contain validation errors.
    document.querySelectorAll('.admin-tabstrip').forEach(function (strip) {
        var state = strip.querySelector('input[data-tab-state]');
        var buttons = strip.querySelectorAll('[data-bs-toggle="tab"]');

        buttons.forEach(function (button) {
            button.addEventListener('shown.bs.tab', function () {
                var id = button.getAttribute('data-tab-id');
                if (state) {
                    state.value = id;
                }
                var url = new URL(window.location.href);
                url.searchParams.set('tab', id.substring(strip.dataset.tabstrip.length + 1));
                window.history.replaceState(null, '', url);
            });
        });

        var firstWithErrors = null;
        strip.querySelectorAll('.tab-pane').forEach(function (pane) {
            var hasErrors = pane.querySelector('.input-validation-error, .field-validation-error');
            if (!hasErrors) {
                return;
            }
            var button = strip.querySelector('[data-bs-target="#' + pane.id + '"]');
            if (button) {
                button.classList.add('has-errors');
                firstWithErrors = firstWithErrors || button;
            }
        });

        var active = strip.querySelector('.nav-link.active');
        if (firstWithErrors && active && !active.classList.contains('has-errors')) {
            bootstrap.Tab.getOrCreateInstance(firstWithErrors).show();
        }
    });

    // Confirmation for destructive buttons.
    document.addEventListener('click', function (event) {
        var trigger = event.target.closest('[data-confirm]');
        if (trigger && !window.confirm(trigger.getAttribute('data-confirm'))) {
            event.preventDefault();
        }
    });

    // Editable collections (product pictures): add and remove rows, then renumber
    // the inputs so MVC model binding receives a contiguous index.
    function reindex(table) {
        table.querySelectorAll('[data-collection-item]').forEach(function (row, index) {
            row.querySelectorAll('input, select, textarea').forEach(function (input) {
                ['name', 'id'].forEach(function (attribute) {
                    var value = input.getAttribute(attribute);
                    if (value) {
                        input.setAttribute(attribute, value.replace(/\[(\d+|__index__)\]|_(\d+)__/, function (match) {
                            return match.charAt(0) === '[' ? '[' + index + ']' : '_' + index + '__';
                        }));
                    }
                });
            });
        });
    }

    document.addEventListener('click', function (event) {
        var add = event.target.closest('[data-collection-add]');
        if (add) {
            var name = add.getAttribute('data-collection-add');
            var template = document.querySelector('template[data-collection-template="' + name + '"]');
            var table = document.querySelector('table[data-collection="' + name + '"]');
            if (template && table) {
                table.tBodies[0].appendChild(template.content.cloneNode(true));
                reindex(table);
            }
            return;
        }

        var remove = event.target.closest('[data-collection-remove]');
        if (remove) {
            var collection = remove.closest('table[data-collection]');
            remove.closest('[data-collection-item]').remove();
            reindex(collection);
        }
    });

    document.addEventListener('input', function (event) {
        if (!event.target.matches('[data-preview-source]')) {
            return;
        }
        var preview = event.target.closest('[data-collection-item]').querySelector('[data-preview]');
        if (preview) {
            preview.src = event.target.value;
        }
    });

    var toggle = document.querySelector('[data-sidebar-toggle]');
    if (toggle) {
        toggle.addEventListener('click', function () {
            document.querySelector('.admin-sidebar').classList.toggle('open');
        });
    }
})();
