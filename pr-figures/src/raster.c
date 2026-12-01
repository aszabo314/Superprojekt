// Minimal z-buffer triangle rasterizer -> G-buffer (triangle id + perspective-correct barycentrics).
// Build: cc -O3 -shared -fPIC -o raster.dylib raster.c
#include <math.h>
#include <stdint.h>

// P: n x 4 floats per vertex = (screen x, screen y, q, invw)
//   q    : depth key, must be linear in screen space (ortho: view depth; perspective: -1/w). smaller = nearer.
//   invw : 1/w for perspective-correct weights (1 for ortho).
// outputs (H*W): qbuf (init to +big by caller), idbuf (init -1), b1/b2 (weights of vertex 1 and 2).
void raster(const float* P, const int32_t* F, int nf, int W, int H,
            float* qbuf, int32_t* idbuf, float* b1buf, float* b2buf)
{
    for (int f = 0; f < nf; f++) {
        const float* a = P + 4 * (int64_t)F[3 * f];
        const float* b = P + 4 * (int64_t)F[3 * f + 1];
        const float* c = P + 4 * (int64_t)F[3 * f + 2];
        if (!(a[3] > 0.f) || !(b[3] > 0.f) || !(c[3] > 0.f)) continue;   // behind the eye / NaN
        double ax = a[0], ay = a[1], bx = b[0], by = b[1], cx = c[0], cy = c[1];
        double area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (area == 0.0 || area != area) continue;
        double minx = fmin(ax, fmin(bx, cx)), maxx = fmax(ax, fmax(bx, cx));
        double miny = fmin(ay, fmin(by, cy)), maxy = fmax(ay, fmax(by, cy));
        if (maxx < 0 || maxy < 0 || minx > W - 1 || miny > H - 1) continue;
        int x0 = (int)fmax(0.0, ceil(minx - 0.5)), x1 = (int)fmin((double)(W - 1), floor(maxx - 0.5));
        int y0 = (int)fmax(0.0, ceil(miny - 0.5)), y1 = (int)fmin((double)(H - 1), floor(maxy - 0.5));
        double inv = 1.0 / area;
        for (int y = y0; y <= y1; y++) {
            double py = y + 0.5;
            for (int x = x0; x <= x1; x++) {
                double px = x + 0.5;
                double w0 = ((bx - px) * (cy - py) - (by - py) * (cx - px)) * inv;
                double w1 = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) * inv;
                double w2 = 1.0 - w0 - w1;
                if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                float q = (float)(w0 * a[2] + w1 * b[2] + w2 * c[2]);
                int64_t i = (int64_t)y * W + x;
                if (q < qbuf[i]) {
                    qbuf[i] = q;
                    idbuf[i] = f;
                    double p0 = w0 * a[3], p1 = w1 * b[3], p2 = w2 * c[3];
                    double s = 1.0 / (p0 + p1 + p2);
                    b1buf[i] = (float)(p1 * s);
                    b2buf[i] = (float)(p2 * s);
                }
            }
        }
    }
}

// Depth-peeling variant: keeps the nearest fragment with q > qmin[i] (per-pixel floor).
void raster_peel(const float* P, const int32_t* F, int nf, int W, int H, const float* qmin,
                 float* qbuf, int32_t* idbuf, float* b1buf, float* b2buf)
{
    for (int f = 0; f < nf; f++) {
        const float* a = P + 4 * (int64_t)F[3 * f];
        const float* b = P + 4 * (int64_t)F[3 * f + 1];
        const float* c = P + 4 * (int64_t)F[3 * f + 2];
        if (!(a[3] > 0.f) || !(b[3] > 0.f) || !(c[3] > 0.f)) continue;
        double ax = a[0], ay = a[1], bx = b[0], by = b[1], cx = c[0], cy = c[1];
        double area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (area == 0.0 || area != area) continue;
        double minx = fmin(ax, fmin(bx, cx)), maxx = fmax(ax, fmax(bx, cx));
        double miny = fmin(ay, fmin(by, cy)), maxy = fmax(ay, fmax(by, cy));
        if (maxx < 0 || maxy < 0 || minx > W - 1 || miny > H - 1) continue;
        int x0 = (int)fmax(0.0, ceil(minx - 0.5)), x1 = (int)fmin((double)(W - 1), floor(maxx - 0.5));
        int y0 = (int)fmax(0.0, ceil(miny - 0.5)), y1 = (int)fmin((double)(H - 1), floor(maxy - 0.5));
        double inv = 1.0 / area;
        for (int y = y0; y <= y1; y++) {
            double py = y + 0.5;
            for (int x = x0; x <= x1; x++) {
                double px = x + 0.5;
                double w0 = ((bx - px) * (cy - py) - (by - py) * (cx - px)) * inv;
                double w1 = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) * inv;
                double w2 = 1.0 - w0 - w1;
                if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                float q = (float)(w0 * a[2] + w1 * b[2] + w2 * c[2]);
                int64_t i = (int64_t)y * W + x;
                if (q < qbuf[i] && q > qmin[i]) {
                    qbuf[i] = q;
                    idbuf[i] = f;
                    double p0 = w0 * a[3], p1 = w1 * b[3], p2 = w2 * c[3];
                    double s = 1.0 / (p0 + p1 + p2);
                    b1buf[i] = (float)(p1 * s);
                    b2buf[i] = (float)(p2 * s);
                }
            }
        }
    }
}
