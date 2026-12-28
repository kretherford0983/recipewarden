// UX-10: show progress while an import runs in the request (ADR 0024), and catch files that are too large before
// uploading them. No inline script (SEC-23); the server checks everything again.
(function () {
    'use strict';
    document.querySelectorAll('form[data-progress]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            var inputs = form.querySelectorAll('input[type=file][data-max-bytes]');
            if (inputs.length > 0) {
                var isZip = function (f) { return /\.zip$/i.test(f.name); };
                var big = [];
                Array.prototype.forEach.call(inputs, function (input) {
                    var max = Number(input.getAttribute('data-max-bytes'));
                    var zipMax = Number(input.getAttribute('data-zip-max-bytes') || max);
                    Array.prototype.forEach.call(input.files, function (f) {
                        if (f.size > (isZip(f) ? zipMax : max)) {
                            big.push(f);
                        }
                    });
                });
                if (big.length > 0) {
                    e.preventDefault();
                    var warn = form.querySelector('.progress');
                    if (warn) {
                        warn.textContent = big.map(function (f) { return f.name; }).join(', ') +
                            (big.every(isZip) ? ': .zip files must be 50 MB or smaller' : ': documents must be 20 MB or smaller (a .zip 50 MB)');
                        warn.hidden = false;
                    }
                    return;
                }
            }
            var status = form.querySelector('.progress');
            if (status) {
                status.textContent = form.getAttribute('data-progress');
                status.hidden = false;
            }
            var button = form.querySelector('button[type=submit]');
            if (button) {
                button.disabled = true;
            }
        });
    });

    // BR-142, AC-160, ADR 0067: photo slots. Two show at first; "Add another photo" opens the next. A chosen photo shows
    // a thumbnail (a data: URL, allowed by the CSP) with Move up and Clear. The server sends the photos in slot order.
    document.querySelectorAll('.photo-slots').forEach(function (list) {
        var slots = Array.prototype.slice.call(list.querySelectorAll('.photo-slot'));
        var visible = Number(list.getAttribute('data-visible') || slots.length);
        var add = list.parentNode.querySelector('[data-add-slot]');
        var canMove = typeof DataTransfer === 'function';
        var input = function (slot) { return slot.querySelector('input[type=file]'); };

        var refresh = function (slot) {
            var file = input(slot).files[0];
            var thumb = slot.querySelector('.photo-thumb');
            slot.querySelector('.slot-actions').hidden = !file;
            if (!file) {
                thumb.hidden = true;
                thumb.removeAttribute('src');
                return;
            }
            var reader = new FileReader();
            reader.onload = function () {
                thumb.src = reader.result;
                thumb.alt = file.name;
                thumb.hidden = false;
            };
            reader.readAsDataURL(file);
        };

        var updateAdd = function () {
            if (add) {
                add.hidden = !slots.some(function (s) { return s.hidden; });
            }
        };

        slots.forEach(function (slot, i) {
            if (i >= visible && input(slot).files.length === 0) {
                slot.hidden = true;
            }
            input(slot).addEventListener('change', function () { refresh(slot); });
            var up = slot.querySelector('[data-slot-up]');
            if (up && !canMove) {
                up.hidden = true;
            }
            if (up && canMove) {
                up.addEventListener('click', function () {
                    var above = slots[i - 1];
                    var mine = new DataTransfer();
                    var theirs = new DataTransfer();
                    Array.prototype.forEach.call(input(slot).files, function (f) { theirs.items.add(f); });
                    Array.prototype.forEach.call(input(above).files, function (f) { mine.items.add(f); });
                    input(above).files = theirs.files;
                    input(slot).files = mine.files;
                    refresh(above);
                    refresh(slot);
                    input(above).focus();
                });
            }
            slot.querySelector('[data-slot-clear]').addEventListener('click', function () {
                input(slot).value = '';
                refresh(slot);
                input(slot).focus();
            });
            refresh(slot);
        });

        if (add) {
            add.addEventListener('click', function () {
                var next = slots.filter(function (s) { return s.hidden; })[0];
                if (next) {
                    next.hidden = false;
                    input(next).focus();
                }
                updateAdd();
            });
        }
        updateAdd();
    });
}());
