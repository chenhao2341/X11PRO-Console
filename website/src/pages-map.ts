import { guideSlugs } from './data/guides';
import { type Locale, routes } from './site';

const locales: readonly Locale[] = ['zh', 'en'];
export const allPages = locales.flatMap(locale => [
  ...Object.entries(routes).map(([type, path]) => ({ locale, path, type, guide: undefined })),
  ...guideSlugs.map(guide => ({ locale, path: routes.guides + guide + '/', type: 'guide', guide }))
]);
