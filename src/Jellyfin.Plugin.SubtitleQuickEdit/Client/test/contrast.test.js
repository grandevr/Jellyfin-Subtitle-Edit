'use strict';
// The panel's colours and the theme hookup in quickedit.css. The colours come from jellyfin-web's theme variables;
// these tests check the defaults after the commas (jellyfin-web's own dark theme) and the light-theme overrides
// against WCAG AA: 4.5:1 for text, 3:1 for the focus ring.
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const css = fs.readFileSync(path.join(__dirname, '..', 'quickedit.css'), 'utf8');
const COLOUR = '(#[0-9a-fA-F]{6}|rgba\\([^)]*\\))';

/** A variable's value in the :root block, or its default when it reads a jellyfin-web theme variable. */
function variable(name, block) {
    const source = block || css;
    const m = new RegExp('--sqe-' + name + ':\\s*(?:var\\(--jf-[\\w-]+,\\s*)?' + COLOUR).exec(source);
    assert.ok(m, '--sqe-' + name + ' is defined');
    return m[1];
}

/** [r, g, b] in 0..255; an rgba() colour is blended over black, the video behind the panel at its darkest. */
function rgb(value) {
    if (value[0] === '#') {
        return [1, 3, 5].map((i) => parseInt(value.slice(i, i + 2), 16));
    }

    const parts = value.replace(/rgba\(|\)/g, '').split(',').map(Number);
    return parts.slice(0, 3).map((c) => c * parts[3]);
}

function luminance(c) {
    const [r, g, b] = c.map((v) => {
        const s = v / 255;
        return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
    });
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function contrast(a, b) {
    const [hi, lo] = [luminance(rgb(a)), luminance(rgb(b))].sort((x, y) => y - x);
    return (hi + 0.05) / (lo + 0.05);
}

test('panel text colours reach 4.5:1 on the panel', () => {
    const bg = variable('bg');
    ['fg', 'muted', 'error', 'warning'].forEach((name) => {
        const ratio = contrast(variable(name), bg);
        assert.ok(ratio >= 4.5, name + ' is ' + ratio.toFixed(2) + ':1');
    });
});

test('the focus ring reaches 3:1 on the panel', () => {
    const ratio = contrast(variable('accent'), variable('bg'));
    assert.ok(ratio >= 3, ratio.toFixed(2) + ':1');
});

test('on the light themes, red and amber text reach 4.5:1 on their panels', () => {
    const block = /:root\[data-theme="light"\][^{]*\{([^}]*)\}/.exec(css);
    assert.ok(block, 'the light-theme block exists');
    // background-paper of jellyfin-web's light and appletv themes.
    ['#e8e8e8', '#eaeaea'].forEach((paper) => {
        ['error', 'warning'].forEach((name) => {
            const ratio = contrast(variable(name, block[1]), paper);
            assert.ok(ratio >= 4.5, name + ' on ' + paper + ' is ' + ratio.toFixed(2) + ':1');
        });
    });
});

test('the panel colours follow jellyfin-web\'s theme variables', () => {
    const root = /:root\s*\{([^}]*)\}/.exec(css)[1];
    [['bg', 'background-paper'], ['fg', 'text-primary'], ['muted', 'text-secondary'], ['line', 'divider'],
        ['accent', 'secondary-main']].forEach(([name, jf]) => {
        assert.match(root, new RegExp('--sqe-' + name + ':\\s*var\\(--jf-palette-' + jf + ','), name);
    });
});

test('themed controls leave their colours, borders and corners to jellyfin-web and the Custom CSS', () => {
    const controls = /\.sqe-(button|cue-text|note|time|new-language|close)(?![\w-])/;
    const rule = /([^{}]+)\{([^{}]*)\}/g;
    let m;
    let checked = 0;
    while ((m = rule.exec(css)) !== null) {
        const selector = m[1].replace(/\/\*[\s\S]*?\*\//g, '').trim();
        if (!controls.test(selector) || /focus-visible|\[readonly\]/.test(selector)) {
            continue;
        }

        checked++;
        assert.doesNotMatch(m[2], /(^|[\s;])(background|border|border-color|border-radius|color)\s*:/,
            selector + ' sets a colour, border or corner');
    }

    assert.ok(checked >= 8, 'found the control rules (' + checked + ')');
});
