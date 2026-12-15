const fs = require('fs');
const path = require('path');
const CleanCSS = require('clean-css');
const sass = require('sass');

// Function to ensure directory exists
function ensureDirectoryExists(dirPath) {
    if (!fs.existsSync(dirPath)) {
        fs.mkdirSync(dirPath, { recursive: true });
        console.log(`Created directory: ${dirPath}`);
    }
}

// Function to minify CSS and copy original files
function minifyAndCopyCSS() {
    const scssInputPath = path.join(__dirname, 'scss/');  // Updated: relative to new location
    const cssOutputPath = path.join(__dirname, 'scss/');  // Updated: relative to new location
    const distOutputPath = path.join(__dirname, '../../wwwroot/dist/css/');  // Updated: adjusted for new __dirname
    const scssOutputFile = 'compiled_style.css';  // Temporary output file for compiled SCSS
    const minifiedOutputFile = 'PromptSpark.min.css';

    // Ensure output directory exists
    ensureDirectoryExists(distOutputPath);

    try {
        // Compile SCSS to CSS with deprecation warnings suppressed
        const result = sass.compile(scssInputPath + 'main.scss', {
            outputStyle: 'expanded',  // Expanded for initial compilation, minification will handle compression
            quietDeps: true,         // Suppress warnings from dependencies (like Bootstrap)
            verbose: false,          // Reduce verbose output
            silenceDeprecations: ['color-functions', 'slash-div', 'legacy-js-api'] // Suppress known Bootstrap deprecations
        });

        // Write the compiled CSS to a temporary file
        fs.writeFileSync(cssOutputPath + scssOutputFile, result.css);

        // Minify the compiled CSS along with other CSS files
        const cssFiles = [cssOutputPath + scssOutputFile];
        
        // Only include site.css if it exists
        const siteCssPath = cssOutputPath + 'site.css';
        if (fs.existsSync(siteCssPath)) {
            cssFiles.push(siteCssPath);
        }

        let output = new CleanCSS({
            level: 2,  // Aggressive optimization
            compatibility: 'ie9' // Ensure compatibility
        }).minify(cssFiles);

        if (output.errors && output.errors.length > 0) {
            console.error('CSS minification errors:', output.errors);
            return;
        }

        if (output.warnings && output.warnings.length > 0) {
            console.warn('CSS minification warnings:', output.warnings);
        }

        // Write the final minified CSS to the distribution folder
        fs.writeFileSync(distOutputPath + minifiedOutputFile, output.styles);
        console.log(`✅ CSS compiled and minified: ${distOutputPath + minifiedOutputFile} (${Math.round(output.styles.length / 1024)}KB)`);

        // Clean up the temporary file
        fs.unlink(cssOutputPath + scssOutputFile, (err) => {
            if (err) {
                console.error('Error deleting temporary file:', err);
            } else {
                console.log('🧹 Temporary CSS file deleted successfully.');
            }
        });

    } catch (error) {
        console.error('❌ Error compiling SCSS:', error);
    }
}

// Run the functions
console.log('🚀 Building PromptSpark assets...');
minifyAndCopyCSS();
console.log('✅ PromptSpark build completed successfully!');
