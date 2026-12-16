// A fresh copy of one of Hoss.Ui's scripts (src/Hoss.Ui/wwwroot) and the scripts it imports, with its own module state:
// import it after browser() has set up the page it expects.
import { register } from 'node:module';

register('./fresh-hooks.mjs', import.meta.url);

const wwwroot = new URL('../../src/Hoss.Ui/wwwroot/', import.meta.url);
let copies = 0;

/**
 * A new instance of src/Hoss.Ui/wwwroot/<name> (and of the Hoss.Ui scripts it imports). With more names, an array of the
 * same copy's modules: fresh('hoss-music.js', 'hoss-feedback.js') is the music and the very feedback module it uses.
 */
export async function fresh(...names) {
  const copy = String(++copies);
  const modules = [];
  for (const name of names) {
    const url = new URL(name, wwwroot);
    url.searchParams.set('fresh', copy);
    modules.push(await import(url.href));
  }
  return names.length === 1 ? modules[0] : modules;
}
