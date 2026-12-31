const { spawnSync } = require('node:child_process');
const fs = require('node:fs');
const path = require('node:path');

const extensionRoot = path.resolve(__dirname, '..');
const repoRoot = path.resolve(extensionRoot, '..', '..', '..');
const serverProject = path.join(repoRoot, 'src', 'Prism.LanguageServer', 'Prism.LanguageServer.csproj');
const outputDir = path.join(extensionRoot, '.server', 'Prism.LanguageServer');

fs.mkdirSync(outputDir, { recursive: true });

const result = spawnSync(
    'dotnet',
    [
        'publish',
        serverProject,
        '-c', 'Debug',
        '-o', outputDir
    ],
    {
        stdio: 'inherit',
        shell: true
    }
);

if (result.status !== 0) {
    process.exit(result.status ?? 1);
}
