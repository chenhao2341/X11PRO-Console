import type { APIRoute } from 'astro';
import { allPages } from '../pages-map';
import { pathFor } from '../site';

export const GET: APIRoute = ({ site }) => {
  const absolute = (url: string) => new URL(url, site).href;
  const entries = allPages.map(({ locale, path }) => {
    const zh = absolute(pathFor('zh', path));
    const en = absolute(pathFor('en', path));
    return [
      '  <url>',
      '    <loc>' + absolute(pathFor(locale, path)) + '</loc>',
      '    <xhtml:link rel="alternate" hreflang="zh-Hans" href="' + zh + '" />',
      '    <xhtml:link rel="alternate" hreflang="en" href="' + en + '" />',
      '    <xhtml:link rel="alternate" hreflang="x-default" href="' + zh + '" />',
      '  </url>'
    ].join('\n');
  });
  return new Response([
    '<?xml version="1.0" encoding="UTF-8"?>',
    '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">',
    ...entries,
    '</urlset>',
    ''
  ].join('\n'), { headers: { 'Content-Type': 'application/xml; charset=utf-8' } });
};
