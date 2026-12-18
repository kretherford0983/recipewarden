// FR-REC-02: reorder ingredient and step lines by dragging, or with the Up/Down buttons (keyboard, NFR-03).
// The textarea stays the source of truth: every move rewrites it, so the form works without this script.
(function () {
  "use strict";

  function lines(textarea) {
    return textarea.value.split("\n").filter(function (l) { return l.trim().length > 0; });
  }

  function write(textarea, items) {
    textarea.value = items.join("\n");
    textarea.dispatchEvent(new Event("input", { bubbles: true })); // refreshes the live parse (htmx)
  }

  function render(textarea, list) {
    var items = lines(textarea);
    list.replaceChildren();
    items.forEach(function (text, index) {
      var li = document.createElement("li");
      li.draggable = true;
      li.dataset.index = String(index);

      var label = document.createElement("span");
      label.className = "reorder-text";
      label.textContent = text; // text only, never HTML

      var up = document.createElement("button");
      up.type = "button";
      up.textContent = "↑";
      up.disabled = index === 0;
      up.setAttribute("aria-label", "Move up: " + text);
      up.addEventListener("click", function () { move(textarea, list, index, index - 1); });

      var down = document.createElement("button");
      down.type = "button";
      down.textContent = "↓";
      down.disabled = index === items.length - 1;
      down.setAttribute("aria-label", "Move down: " + text);
      down.addEventListener("click", function () { move(textarea, list, index, index + 1); });

      li.addEventListener("dragstart", function (e) { e.dataTransfer.setData("text/plain", String(index)); });
      li.addEventListener("dragover", function (e) { e.preventDefault(); });
      li.addEventListener("drop", function (e) {
        e.preventDefault();
        var from = parseInt(e.dataTransfer.getData("text/plain"), 10);
        if (!isNaN(from)) { move(textarea, list, from, index); }
      });

      li.append(label, up, down);
      list.append(li);
    });
  }

  function move(textarea, list, from, to) {
    var items = lines(textarea);
    if (to < 0 || to >= items.length || from === to) { return; }
    var moved = items.splice(from, 1)[0];
    items.splice(to, 0, moved);
    write(textarea, items);
    render(textarea, list);
    var buttons = list.querySelectorAll("li")[to].querySelectorAll("button");
    if (buttons.length) { (to < from ? buttons[0] : buttons[1]).focus(); }
  }

  document.querySelectorAll("textarea[data-reorder]").forEach(function (textarea) {
    var toggle = document.createElement("button");
    toggle.type = "button";
    toggle.className = "reorder-toggle";
    toggle.textContent = "Reorder lines";
    toggle.setAttribute("aria-expanded", "false");

    var list = document.createElement("ol");
    list.className = "reorder-list";
    list.hidden = true;

    toggle.addEventListener("click", function () {
      var open = list.hidden;
      list.hidden = !open;
      toggle.setAttribute("aria-expanded", String(open));
      if (open) { render(textarea, list); }
    });
    textarea.addEventListener("input", function () { if (!list.hidden) { render(textarea, list); } });
    textarea.after(toggle, list);
  });
})();

// ADR 0016, UX-13: tag picker as a dropdown multi-select. The filter hides tags that do not match; the chips in
// the closed box follow the ticked checkboxes; Escape or a click outside closes it. The checkboxes themselves (and
// opening and closing) work without this script.
(function () {
  "use strict";

  function chips(picker) {
    var value = picker.querySelector("[data-multiselect-value]");
    if (!value) { return; }
    var names = [];
    picker.querySelectorAll(".tag-options input[type=checkbox]:checked").forEach(function (box) {
      names.push(box.parentElement.textContent.trim());
    });
    value.textContent = "";
    if (names.length === 0) {
      var empty = document.createElement("span");
      empty.className = "placeholder";
      empty.textContent = "Choose tags";
      value.appendChild(empty);
      return;
    }
    names.forEach(function (name) {
      var chip = document.createElement("span");
      chip.className = "chip";
      chip.textContent = name; // text, never HTML (SEC-22)
      value.appendChild(chip);
    });
  }

  function init() {
    var filter = document.querySelector("[data-tag-filter]");
    if (!filter) { return; }
    var picker = filter.closest(".tag-picker");
    var menu = picker.querySelector("[data-multiselect]");
    filter.hidden = false;
    filter.addEventListener("input", function () {
      var term = filter.value.trim().toLowerCase();
      picker.querySelectorAll("[data-tag-group]").forEach(function (group) {
        var any = false;
        group.querySelectorAll(".tag-options label").forEach(function (label) {
          var match = term.length === 0 || label.textContent.toLowerCase().indexOf(term) >= 0;
          label.hidden = !match;
          any = any || match;
        });
        group.hidden = !any;
      });
    });
    filter.addEventListener("keydown", function (event) {
      if (event.key === "Enter") { event.preventDefault(); } // never submit the recipe from the filter
    });
    picker.addEventListener("change", function () { chips(picker); });
    if (menu) {
      menu.addEventListener("toggle", function () { if (menu.open) { filter.focus(); } });
      document.addEventListener("click", function (event) {
        if (menu.open && !menu.contains(event.target)) { menu.open = false; }
      });
      menu.addEventListener("keydown", function (event) {
        if (event.key === "Escape" && menu.open) {
          menu.open = false;
          menu.querySelector("summary").focus();
        }
      });
    }
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", init);
  } else {
    init();
  }
})();

// BR-138, BR-139, BR-140, ADR 0065 (#72): the formatting toolbar and the Steps Edit / Preview tabs. The boxes stay
// plain text: every button only inserts the Markdown a person could type ("## Name", "**Heading:**", "**bold**",
// "*italic*", "++underline++"), and a second click takes it off again. Edits go through insertText where the browser
// has it, so Ctrl+Z undoes them. Without this script the toolbars and tabs stay hidden and the boxes work as before.
(function () {
  "use strict";

  var INLINE = { bold: "**", italic: "*", underline: "++" };
  var KEYS = { b: "bold", i: "italic", u: "underline" };

  // Replaces value[start..end] with text and selects selStart..selEnd (offsets from start).
  function replace(textarea, start, end, text, selStart, selEnd) {
    textarea.focus();
    textarea.setSelectionRange(start, end);
    var done = false;
    try { done = document.execCommand("insertText", false, text); } catch (e) { done = false; }
    if (!done || textarea.value.substring(start, start + text.length) !== text) {
      textarea.setRangeText(text, start, end, "end");
      textarea.dispatchEvent(new Event("input", { bubbles: true }));
    }
    textarea.setSelectionRange(start + selStart, start + selEnd);
  }

  function endsWithMarker(text, marker) {
    if (!text.endsWith(marker)) { return false; }
    // "*" must not be the end of a bold "**" unless it is "***" (bold and italic).
    return marker !== "*" || !text.endsWith("**") || text.endsWith("***");
  }

  function startsWithMarker(text, marker) {
    if (!text.startsWith(marker)) { return false; }
    return marker !== "*" || !text.startsWith("**") || text.startsWith("***");
  }

  function inline(textarea, kind) {
    var marker = INLINE[kind];
    var value = textarea.value;
    var start = textarea.selectionStart;
    var end = textarea.selectionEnd;
    var before = value.substring(0, start);
    var after = value.substring(end);
    var selected = value.substring(start, end);
    var m = marker.length;

    if (selected.length === 0) {
      if (endsWithMarker(before, marker) && startsWithMarker(after, marker)) {
        replace(textarea, start - m, end + m, "", 0, 0); // an empty pair: take it off
      } else {
        replace(textarea, start, end, marker + marker, m, m); // type inside the markers
      }
      return;
    }

    if (selected.length >= 2 * m && startsWithMarker(selected, marker) && endsWithMarker(selected, marker)) {
      var inner = selected.substring(m, selected.length - m);
      replace(textarea, start, end, inner, 0, inner.length);
      return;
    }

    if (endsWithMarker(before, marker) && startsWithMarker(after, marker)) {
      replace(textarea, start - m, end + m, selected, 0, selected.length);
      return;
    }

    // Markers must touch the words, so spaces at the edges of the selection stay outside.
    var lead = selected.length - selected.replace(/^\s+/, "").length;
    var trail = selected.length - selected.replace(/\s+$/, "").length;
    var core = selected.substring(lead, selected.length - trail);
    if (core.length === 0) { return; }
    var text = selected.substring(0, lead) + marker + core + marker + selected.substring(selected.length - trail);
    replace(textarea, start, end, text, lead + m, lead + m + core.length);
  }

  function lineAt(textarea) {
    var value = textarea.value;
    var start = value.lastIndexOf("\n", textarea.selectionStart - 1) + 1;
    var end = value.indexOf("\n", textarea.selectionStart);
    if (end < 0) { end = value.length; }
    return { start: start, end: end, text: value.substring(start, end) };
  }

  function section(textarea) {
    var line = lineAt(textarea);
    var marked = /^\s*#{2,3}\s*/.exec(line.text);
    var text;
    if (marked) {
      text = line.text.substring(marked[0].length);
    } else {
      // "Rice:" or "1. Rice" become "## Rice"
      var name = line.text.trim().replace(/^(?:\d+\s*[.)]|[-*•](?=\s))\s*/, "").replace(/:\s*$/, "");
      text = "## " + name;
    }
    replace(textarea, line.start, line.end, text, text.length, text.length);
  }

  function heading(textarea) {
    var line = lineAt(textarea);
    var parts = /^(\s*(?:\d+\s*[.)]\s*|[-•]\s+)?)(.*)$/.exec(line.text);
    var prefix = parts[1];
    var rest = parts[2];
    var text;
    var caret;

    var existing = /^\*\*(.+?)(?::\*\*|\*\*:)\s*(.*)$/.exec(rest);
    if (existing) {
      // Already a heading: take it off, keeping the words.
      text = prefix + existing[1] + (existing[2] ? " " + existing[2] : "");
      caret = text.length;
    } else {
      var bold = /^\*\*(.+?)\*\*\s*(.*)$/.exec(rest);
      var selStart = textarea.selectionStart - line.start - prefix.length;
      var selEnd = textarea.selectionEnd - line.start - prefix.length;
      var title;
      var body;
      if (bold) {
        title = bold[1];
        body = bold[2];
      } else if (selEnd > selStart && selStart >= 0 && selEnd <= rest.length) {
        title = rest.substring(selStart, selEnd).trim();
        body = (rest.substring(0, selStart) + " " + rest.substring(selEnd).replace(/^[\s.:,-]+/, "")).trim();
      } else {
        title = rest.trim();
        body = "";
      }
      title = title.replace(/[:.]\s*$/, "");
      if (title.length === 0) {
        text = prefix + "**:**";
        caret = prefix.length + 2; // type the heading between ** and :**
      } else {
        text = prefix + "**" + title + ":**" + (body ? " " + body : "");
        caret = text.length;
      }
    }
    replace(textarea, line.start, line.end, text, caret, caret);
  }

  function apply(textarea, kind) {
    if (INLINE[kind]) { inline(textarea, kind); }
    else if (kind === "section") { section(textarea); }
    else if (kind === "heading") { heading(textarea); }
  }

  document.querySelectorAll("[data-md-toolbar]").forEach(function (toolbar) {
    var textarea = document.getElementById(toolbar.getAttribute("data-md-toolbar"));
    if (!textarea) { return; }
    toolbar.hidden = false;
    toolbar.addEventListener("mousedown", function (event) {
      if (event.target.closest("button")) { event.preventDefault(); } // keep the selection in the box
    });
    toolbar.addEventListener("click", function (event) {
      var button = event.target.closest("button[data-md]");
      if (button) { apply(textarea, button.getAttribute("data-md")); }
    });
    if (toolbar.hasAttribute("data-md-inline")) {
      textarea.addEventListener("keydown", function (event) {
        if (!(event.ctrlKey || event.metaKey) || event.altKey || event.shiftKey) { return; }
        var kind = KEYS[event.key.toLowerCase()];
        if (kind) {
          event.preventDefault();
          apply(textarea, kind);
        }
      });
    }
  });

  // Edit / Preview tabs (WAI-ARIA tabs pattern). htmx fetches the preview when Preview is clicked.
  document.querySelectorAll("[data-editor-tabs]").forEach(function (tablist) {
    var tabs = Array.prototype.slice.call(tablist.querySelectorAll("[role=tab]"));
    tablist.hidden = false;

    function select(tab, focus) {
      tabs.forEach(function (t) {
        var on = t === tab;
        t.setAttribute("aria-selected", String(on));
        t.tabIndex = on ? 0 : -1;
        var panel = document.getElementById(t.getAttribute("aria-controls"));
        if (panel) { panel.hidden = !on; }
      });
      if (focus) { tab.focus(); }
    }

    tabs.forEach(function (tab, index) {
      tab.addEventListener("click", function () { select(tab, false); });
      tab.addEventListener("keydown", function (event) {
        var next = null;
        if (event.key === "ArrowRight") { next = tabs[(index + 1) % tabs.length]; }
        else if (event.key === "ArrowLeft") { next = tabs[(index - 1 + tabs.length) % tabs.length]; }
        else if (event.key === "Home") { next = tabs[0]; }
        else if (event.key === "End") { next = tabs[tabs.length - 1]; }
        if (next) {
          event.preventDefault();
          select(next, true);
          next.click();
        }
      });
    });
  });
})();
