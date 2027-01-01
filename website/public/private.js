// Does a text look as if it holds an email address or a phone number? It's only a hint for the person
// who writes it: pressing Send a second time sends the message anyway.

const EMAIL = /[^\s@]+@[^\s@]+\.[^\s@]{2,}|\S\s*[([{]\s*at\s*[)\]}]\s*\S/i;
// Eight or more digits that are written like a phone number.
const PHONE = /\d(?:[ ().\/-]{0,3}\d){7,}/;
// What people write in a problem report, and what isn't a phone number.
const HARMLESS = [
  /(?<!\d)(?:\d{4}-\d\d?-\d\d?|\d\d?([.\/])\d\d?\1\d{4})(?!\d)/g, // dates
  /(?<![\d.])(?!\d\d(?:\.\d\d){3}(?!\d))\d+(?:\.\d+){3}(?![\d.]*\d)/g, // versions like 10.0.26100.4652, but not 12.34.56.78
  /(?<![\d.])[1-9]\d*\.\d+(?![\d.]*\d)/g, // 26100.4652
  /\d[\d .\/]*(?=\s?(?:bpm|fps|ms|hz|px|mb|gb)\b)/gi, // 120 130 140 bpm
];

/** Other digits and dashes become the usual ones, and invisible signs disappear. */
const plain = text => text.normalize('NFKC')
  .replace(/\p{Default_Ignorable_Code_Point}/gu, '')
  .replace(/[\u0660-\u0669\u06f0-\u06f9]/g, digit => digit.charCodeAt(0) & 15)
  .replace(/[\u2010-\u2015\u2212]/g, '-');

export function looksPrivate(text) {
  const all = plain(text);
  return EMAIL.test(all) || PHONE.test(HARMLESS.reduce((left, sort) => left.replace(sort, 'x'), all));
}
