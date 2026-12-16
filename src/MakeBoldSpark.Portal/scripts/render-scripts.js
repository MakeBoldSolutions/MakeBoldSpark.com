'use strict';
const fs = require('fs');
const path = require('path');
const UglifyJS = require('uglify-js');

const nodeModules = path.join(__dirname, '../node_modules/');
const outputPath = path.join(__dirname, '../wwwroot/dist/js/');

module.exports = function renderScripts() {
    if (!fs.existsSync(outputPath)) {
        fs.mkdirSync(outputPath, { recursive: true });
    }

    // Loaded on every page. Order matters: each entry may depend on the ones before it.
    bundle('webspark.min.js', [
        ['jQuery', 'jquery/dist/jquery.js'],
        ['Bootstrap', 'bootstrap/dist/js/bootstrap.bundle.js'],
        ['DataTables', 'datatables.net/js/dataTables.js'],
        ['DataTables BS5', 'datatables.net-bs5/js/dataTables.bootstrap5.js'],
        ['DataTables ColReorder', 'datatables.net-colreorder/js/dataTables.colReorder.js'],
        ['DataTables ColReorder BS5', 'datatables.net-colreorder-bs5/js/colReorder.bootstrap5.js'],
        ['SignalR', '@microsoft/signalr/dist/browser/signalr.js'],
        ['Marked', 'marked/marked.min.js'],
        ['DOMPurify', 'dompurify/dist/purify.min.js'],
        ['WebSpark Custom', path.join(__dirname, '../src/js/webspark.js')],
    ]);

    // DataTables export buttons (copy / CSV / Excel / PDF / print) with JSZip and pdfMake.
    // Heavy (pdfMake's fonts alone are ~1MB), so only pages that show export buttons load it,
    // after webspark.min.js: <script src="/dist/js/datatables-export.min.js"></script>
    bundle('datatables-export.min.js', [
        ['JSZip', 'jszip/dist/jszip.js'],
        ['pdfMake', 'pdfmake/build/pdfmake.js'],
        ['pdfMake Fonts', 'pdfmake/build/vfs_fonts.js'],
        ['DataTables Buttons', 'datatables.net-buttons/js/dataTables.buttons.js'],
        ['DataTables Buttons BS5', 'datatables.net-buttons-bs5/js/buttons.bootstrap5.js'],
        ['Buttons HTML5', 'datatables.net-buttons/js/buttons.html5.js'],
        ['Buttons Print', 'datatables.net-buttons/js/buttons.print.js'],
        ['Buttons ColVis', 'datatables.net-buttons/js/buttons.colVis.js'],
    ]);
};

function bundle(outputFile, entries) {
    const resolved = entries.map(([name, file]) => [name, path.isAbsolute(file) ? file : path.join(nodeModules, file)]);
    const missing = resolved.filter(([, file]) => !fs.existsSync(file));
    if (missing.length) {
        missing.forEach(([name, file]) => console.error(`? Missing file: ${name} at ${file}`));
        return;
    }

    const files = Object.fromEntries(resolved.map(([, file]) => [path.basename(file), fs.readFileSync(file, 'utf8')]));
    const result = UglifyJS.minify(files, {
        compress: {
            drop_console: false,  // Keep console logs for debugging
            drop_debugger: true,
            passes: 2
        },
        mangle: true,
        sourceMap: false
    });

    if (result.error) {
        console.error(`? Error minifying ${outputFile}:`, result.error);
        return;
    }
    fs.writeFileSync(path.join(outputPath, outputFile), result.code);
    console.log(`? JavaScript compiled and minified: ${path.join(outputPath, outputFile)} (${Math.round(result.code.length / 1024)}KB)`);
}
