// Copies the chat from src to dist. Needs only Node, no packages.
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');

const src = path.join(__dirname, 'src');
const dist = path.join(__dirname, 'dist');

const pages = ['index.html', 'v2/index.html'];

// Copied whole, because the chat picks files from these by name while it runs.
// Everything else ships only if a page links to it, so stray files in src stay out of the app.
const folders = ['v2/styles', 'fonts/webfonts'];

fs.rmSync(dist, { recursive: true, force: true });

for (const folder of folders) {
    fs.cpSync(path.join(src, folder), path.join(dist, folder), { recursive: true });
}

for (const page of pages) {
    const html = fs
        .readFileSync(path.join(src, page), 'utf8')
        .replace(/<!--[\s\S]*?-->/g, '')
        .replace(/(\s(?:src|href)=")([^"]+)"/g, (match, start, url) => {
            if (/^(?:[a-z]+:|#)/i.test(url)) return match;

            // A missing file throws here and stops the build.
            const file = path.posix.join(path.posix.dirname(page), url);
            const bytes = fs.readFileSync(path.join(src, file));
            write(file, bytes);

            // The address changes with the content, so the browser never uses an outdated copy after an update.
            const hash = crypto.createHash('sha256').update(bytes).digest('hex').slice(0, 12);
            return `${start}${url}?v=${hash}"`;
        });

    write(page, html);
}

function write(file, content) {
    const target = path.join(dist, file);
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.writeFileSync(target, content);
}
