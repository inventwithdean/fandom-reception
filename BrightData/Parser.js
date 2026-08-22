// Grabs the canonical link to ensure we use the right domain (Ben10, Tomb Raider, etc.)
const canonicalUrl = $('link[rel="canonical"]').attr('href') || 'https://fandom.com';
const baseUrl = new URL(canonicalUrl).origin;

const toAbsoluteUrl = (relativeUrl) => {
    if (!relativeUrl) return null;
    if (relativeUrl.startsWith('http')) return relativeUrl;
    return new URL(relativeUrl, baseUrl).href;
};

// Targets Fandom's universal portable-infobox class, ignoring dynamic hashes
let mainImageSrc = $('aside.portable-infobox .pi-image-thumbnail').first().attr('src')
    || $('aside.portable-infobox .pi-image-thumbnail').first().attr('data-src');

// Fandom compresses images and adds long query strings. This slices off the garbage 
// to give your Unity UI the clean, maximum-resolution image URL.
if (mainImageSrc && mainImageSrc.includes('/revision/')) {
    mainImageSrc = mainImageSrc.split('/revision/')[0];
}

// Clone the content so we can destroy junk elements without breaking the rest of the page
const $content = $('.mw-parser-output').clone();

// Nuke tables of contents, sidebars, scripts, infoboxes, and tables
$content.find('.toc, aside, .mw-editsection, script, style, table, .navbox').remove();

const paragraphs = [];
// Iterate only through actual paragraph tags
$content.find('p').each((_, el) => {
    let text = $(el).text().trim();

    // RegEx to strip out wiki citation brackets (e.g., "[1]", "[2]") so TTS doesn't read them
    text = text.replace(/\[\d+\]/g, '');

    // Only keep substantial sentences, avoiding empty tags or single-word weirdness
    if (text.length > 20) {
        paragraphs.push(text);
    }
});

// Join the cleaned paragraphs with double line breaks for DeepSeek's context window
const cleanLoreText = paragraphs.join('\n\n');


const top_links = [];
const seenUrls = new Set();

// Extract links from the *cleaned* paragraphs to ensure they are lore-relevant
$('.mw-parser-output p a[href^="/wiki/"]').each((_, el) => {
    if (top_links.length >= 5) return false; // Break loop at 5

    const $link = $(el);
    const href = $link.attr('href');
    const text = $link.text().trim();

    // Ignore categories, files, special pages, and empty text
    if (!href || !text || href.includes(':') || text.startsWith('[')) {
        return;
    }

    const absoluteUrl = toAbsoluteUrl(href);
    if (seenUrls.has(absoluteUrl)) return;
    seenUrls.add(absoluteUrl);

    top_links.push({
        link_text: text,
        link_url: absoluteUrl
    });
});

return {
    lore_content: cleanLoreText,
    image_url: mainImageSrc,
    top_links: top_links
};