import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { appConfig } from './app/app.config';
import { AppConfig, configProblem } from './app/core/config';

async function start(): Promise<void> {
  // A missing file is answered with index.html, which is not JSON.
  const config: AppConfig | null = await fetch('config.json', { cache: 'no-store' })
    .then((response) => (response.ok ? response.json() : null))
    .catch(() => null);

  const problem = configProblem(config);
  if (problem) {
    const message = document.createElement('div');
    message.className = 'state';
    message.setAttribute('role', 'alert');
    message.textContent = `PayCore is not configured. ${problem}`;
    document.body.replaceChildren(message);
    return;
  }

  await bootstrapApplication(App, appConfig(config!));
}

start().catch((error) => console.error(error));
