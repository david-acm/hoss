// Module hooks for fresh.mjs: a script imported with ?fresh=N passes the same N on to the Hoss.Ui scripts it imports
// (hoss-music.js -> hoss-feedback.js), so each test gets its own copy of their module state; and Hoss.Ui's scripts load
// as ES modules (wwwroot has no package.json to say so).
const ours = /\/src\/Hoss\.Ui\/wwwroot\/hoss-[\w-]+\.js$/;

export async function resolve(specifier, context, next) {
  const resolved = await next(specifier, context);
  const fresh = context.parentURL && new URL(context.parentURL).searchParams.get('fresh');
  const url = new URL(resolved.url);
  if (fresh && url.protocol === 'file:' && ours.test(url.pathname) && !url.search) {
    url.searchParams.set('fresh', fresh);
    return { ...resolved, url: url.href };
  }
  return resolved;
}

export async function load(url, context, next) {
  return ours.test(new URL(url).pathname) ? next(url, { ...context, format: 'module' }) : next(url, context);
}
