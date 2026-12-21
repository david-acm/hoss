// hoss-app-store.js: iOS mobile browser detection (iPhone, iPad, iPod, iPadOS desktop-class Safari)
// while keeping desktop macOS/Windows/Linux and Android devices out.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { isIosMobile } from '../../src/Hoss.Ui/wwwroot/hoss-app-store.js';

test('detects iPhone, iPad, and iPod user agents', () => {
  assert.equal(isIosMobile({ userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1' }), true);
  assert.equal(isIosMobile({ userAgent: 'Mozilla/5.0 (iPad; CPU OS 18_1 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1' }), true);
  assert.equal(isIosMobile({ userAgent: 'Mozilla/5.0 (iPod touch; CPU iPhone OS 15_0 like Mac OS X) AppleWebKit/605.1.15' }), true);
});

test('detects iPadOS desktop-class Safari via MacIntel/Macintosh + multi-touch', () => {
  assert.equal(isIosMobile({
    userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15',
    platform: 'MacIntel',
    maxTouchPoints: 5,
  }), true);
  assert.equal(isIosMobile({
    userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15',
    platform: '',
    maxTouchPoints: 5,
  }), true);
});

test('rejects desktop browsers, Android, Windows Phone, and missing navigator', () => {
  assert.equal(isIosMobile(null), false);
  assert.equal(isIosMobile({}), false);
  assert.equal(isIosMobile({
    userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36',
    platform: 'MacIntel',
    maxTouchPoints: 0,
  }), false);
  assert.equal(isIosMobile({
    userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36',
    platform: 'Win32',
    maxTouchPoints: 10,
  }), false);
  assert.equal(isIosMobile({
    userAgent: 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 Mobile Safari/537.36',
    platform: 'Linux armv8l',
    maxTouchPoints: 5,
  }), false);
  assert.equal(isIosMobile({
    userAgent: 'Mozilla/5.0 (Windows Phone 10.0; Android 6.0.1; Microsoft; Lumia 950) like iPhone OS 7_0_3',
    platform: 'Win32',
    maxTouchPoints: 5,
  }), false);
});
