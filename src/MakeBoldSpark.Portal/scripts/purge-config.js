'use strict';
// PurgeCSS settings for webspark.min.css.
// Content = everything that can emit a class name (views, scripts, nav JSON, C# strings).
// Anything added at runtime by Bootstrap JS, ASP.NET validation or icon fonts is safelisted.
const upath = require('upath');
const root = upath.resolve(upath.dirname(__filename), '..');

module.exports = {
    content: [
        `${root}/Views/**/*.cshtml`,
        `${root}/Areas/**/*.cshtml`,
        `${root}/Areas/**/*.json`,
        `${root}/Views/**/*.json`,
        `${root}/Areas/**/*.cs`,
        `${root}/Controllers/**/*.cs`,
        `${root}/TagHelpers/**/*.cs`,
        `${root}/Utilities/**/*.cs`,
        `${root}/wwwroot/js/*.js`,
        `${root}/wwwroot/css/*.css`,
        `${root}/wwwroot/dist/js/*.js`,
        `${root}/wwwroot/dist/docspark-viewer/*.js`,
        `${root}/src/js/**/*.js`,
        `${root}/src/docspark-viewer/**/*.jsx`,
        `${root}/src/promptspark/**/*.js`,
        `${root}/../MakeBoldSpark.Core/**/*.cs`,
        `${root}/../MakeBoldSpark.Recipe/**/*.cs`,
        `${root}/../PromptSpark.Domain/**/*.cs`,
        `${root}/../TriviaSpark.Domain/**/*.cs`,
        `${root}/../DocSpark/**/*.cs`,
    ],
    // keep @font-face, keyframes and custom properties as-is
    fontFace: false,
    keyframes: false,
    variables: false,
    safelist: {
        standard: [
            'show', 'showing', 'hide', 'fade', 'collapse', 'collapsing', 'collapsed', 'active', 'disabled',
            'open', 'was-validated', 'valid', 'invalid', 'is-valid', 'is-invalid', 'dropup', 'dropend', 'dropstart',
            'sticky-top', 'fixed-top', 'navbar-scrolled', 'tooltip', 'popover', 'bs-tooltip-auto', 'bs-popover-auto',
        ],
        deep: [/^modal/, /^offcanvas/, /^carousel/, /^toast/, /^tooltip/, /^popover/, /^dropdown/, /^spinner/, /^placeholder/],
        greedy: [
            /^bi-/, /^bi$/, /^fa/, /^field-validation/, /^input-validation/, /^validation-summary/,
            /^col-/, /^row/, /^container/, /^g[xy]?-/, /^data-/, /^was-validated/,
            // third-party plugin markup generated at runtime (DataTables + extensions, Prism)
            /^dt/, /^dataTable/, /^dataTables/, /^dtr-/, /^dtcr-/, /^sorting/, /^paginate_button/, /^token/, /^language-/, /^line-numbers/,
        ],
    },
};
