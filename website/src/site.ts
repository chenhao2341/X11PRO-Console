import release from './data/release.json';

export { release };
export type Locale = 'zh' | 'en';
export type Asset = keyof typeof release.assets;
export type Channel = 'github' | 'gitcode';

export const product = 'X11PRO Console';
export const developer = 'chenhao2341';
export const base = import.meta.env.BASE_URL.replace(/\/$/, '');
export const date = release.publishedAt.slice(0, 10);
export const source = release.githubRepository;
export const mirror = release.gitcodeRepository;
export const issues = source + '/issues';
export const webConfigurator = 'https://x1a11.yjx2012.com/';

export const language = {
  zh: { lang: 'zh-Hans', hreflang: 'zh-Hans', openGraph: 'zh_CN' },
  en: { lang: 'en', hreflang: 'en', openGraph: 'en_US' }
};
export const routes = { home: '/', download: '/download/', guides: '/guides/', about: '/about/', changes: '/changelog/' };
export const pathFor = (locale: Locale, path = '/') => base + (locale === 'en' ? '/en' : '') + path;
export const assetPath = (name: string) => base + '/' + name;
export const siteLink = (url: string) => url.startsWith('/') ? base + url : url;
export const history = { github: source + '/releases', gitcode: mirror + '/releases' };
export const releasePage = {
  github: history.github + '/tag/' + release.tag,
  gitcode: history.gitcode + '/' + release.tag
};
export const download = (channel: Channel, asset: Asset) => history[channel] + '/download/' + release.tag + '/' + release.assets[asset].name;
export const repoFile = (file: string, ref = release.tag) => source + '/blob/' + ref + '/' + file;
