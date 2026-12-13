// Placeholder for the browser prototype (issue #9, owner @Yusf-afk).
// It only shows that the UI can import the engine; replace freely.
import { createRng } from '@game/engine';

const app = document.querySelector<HTMLDivElement>('#app');
if (app) {
  const roll = createRng('hello')().toFixed(3);
  app.textContent = `Game prototype: engine connected (test roll ${roll}).`;
}
