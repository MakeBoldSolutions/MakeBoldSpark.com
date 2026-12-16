'use strict';
const fs = require('fs');
const upath = require('upath');
const sh = require('shelljs');
const glob = require('glob');
const path = require('path');

module.exports = function renderAssets() {
    const sourcePath = upath.resolve(upath.dirname(__filename), '../src/assets');
    const destPath = upath.resolve(upath.dirname(__filename), '../wwwroot/.');

    // Copy all files from src/assets to wwwroot
    const assetFiles = glob.sync('**/*', { cwd: sourcePath, nodir: true });
    assetFiles.forEach((file) => {
        const sourceFile = path.join(sourcePath, file);
        const destFile = path.join(destPath, file);
        sh.mkdir('-p', path.dirname(destFile));
        sh.cp(sourceFile, destFile);
    });

    // Define paths for Bootstrap Icons fonts
    const bootstrapIconsFontPath = upath.resolve(upath.dirname(__filename), '../node_modules/bootstrap-icons/font/fonts');

    // Updated destination path for Bootstrap Icons fonts
    const fontsDestPath = upath.resolve(destPath, 'dist/css/fonts'); // Directly in fonts without sub-folder

    // Copy Bootstrap Icons fonts directly into the fonts directory
    if (fs.existsSync(bootstrapIconsFontPath)) {
        const bootstrapFontFiles = glob.sync('**/*.woff2', { cwd: bootstrapIconsFontPath, nodir: true });
        bootstrapFontFiles.forEach((file) => {
            const sourceFile = path.join(bootstrapIconsFontPath, file);
            const destFile = path.join(fontsDestPath, file); // Direct copy without sub-folder
            sh.mkdir('-p', path.dirname(destFile)); // Ensure directory exists
            sh.cp(sourceFile, destFile);
            console.log(`Copied: ${sourceFile} to ${destFile}`);
        });
    } else {
        console.error(`Bootstrap Icons fonts path not found: ${bootstrapIconsFontPath}`);
    }

    console.log('Assets and fonts copying completed!');
};
