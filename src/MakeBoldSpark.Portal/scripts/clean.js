const sh = require('shelljs');
const fs = require('fs');
const upath = require('upath');

const wwwrootPath = upath.resolve(upath.dirname(__filename), '../wwwroot');
const distPath = upath.resolve(wwwrootPath, 'dist');

console.log('?? Cleaning build artifacts...');

// Remove only the dist directory contents, not the entire wwwroot
if (sh.test('-d', distPath)) {
    sh.rm('-rf', `${distPath}/*`);
    console.log('? Cleaned dist directory');
} else {
    console.log('??  Dist directory does not exist, skipping clean');
}

// Ensure required directory structure exists
const requiredDirs = [
    upath.resolve(distPath, 'css'),
    upath.resolve(distPath, 'js'),
    upath.resolve(distPath, 'images'),
    upath.resolve(distPath, 'fonts')
];

requiredDirs.forEach(dir => {
    if (!fs.existsSync(dir)) {
        fs.mkdirSync(dir, { recursive: true });
        console.log(`?? Created directory: ${dir}`);
    }
});

console.log('? Clean completed successfully!');

