const { spawn } = require('node:child_process');
const path = require('node:path');

const extensionRoot = path.resolve(__dirname, '..');
const workspaceRoot = path.resolve(extensionRoot, '..', '..', 'prism-std');

const child = spawn(
    'code',
    [
        '--new-window',
        `--extensionDevelopmentPath=${extensionRoot}`,
        '--inspect-extensions=9229',
        workspaceRoot
    ],
    {
        stdio: 'inherit',
        shell: true
    }
);

child.on('exit', (code) => {
    process.exit(code ?? 0);
});
