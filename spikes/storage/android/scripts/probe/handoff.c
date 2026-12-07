// The emulator's eager RAM load, outside the emulator, to see what its inner loop costs on a
// machine. The emulator's loop (RamLoader::readAllPages, for a snapshot saved with compression)
// reads each page's compressed bytes with one pread and hands them to a pool of as many threads
// as the machine has processors, in turn, each thread with a queue and a condition variable of
// its own; a thread with nothing queued sleeps, so nearly every page wakes a sleeping thread.
//
//   handoff <file> <pages> <workers>
//
// reads <pages> pieces of 2 KB from <file> (in the page cache after the first pass) and hands
// each to one of <workers> threads in turn, which copies 4 KB, standing in for the decompression.
// With 0 workers the reading thread copies by itself, as the emulator's loop does for a snapshot
// saved without compression. It prints the time a page and the reading thread's processor time.
//
//   handoff <file> pingpong
//
// times the primitives: a pread of 2 KB, a system call that does nothing, and a round in which
// one thread wakes a sleeping thread and sleeps until that thread wakes it back, with both on one
// processor and on two.
#define _GNU_SOURCE
#include <fcntl.h>
#include <pthread.h>
#include <sched.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <unistd.h>

#define QUEUE 4096
typedef struct {
    pthread_mutex_t m;
    pthread_cond_t c;
    char* items[QUEUE];
    int head, tail, stop;
    pthread_t t;
} Worker;

static char sink[4096 * 64];

static double now(void) {
    struct timespec t;
    clock_gettime(CLOCK_MONOTONIC, &t);
    return t.tv_sec + t.tv_nsec / 1e9;
}

static void pin(int cpu) {
    cpu_set_t s;
    CPU_ZERO(&s);
    CPU_SET(cpu, &s);
    pthread_setaffinity_np(pthread_self(), sizeof s, &s);
}

static void* work(void* arg) {
    Worker* w = arg;
    char out[4096];
    pthread_mutex_lock(&w->m);
    for (;;) {
        while (w->head == w->tail && !w->stop) pthread_cond_wait(&w->c, &w->m);
        if (w->head == w->tail && w->stop) break;
        char* item = w->items[w->head];
        w->head = (w->head + 1) % QUEUE;
        pthread_mutex_unlock(&w->m);
        memcpy(out, item, 2048);
        memcpy(out + 2048, item, 2048);
        free(item);
        pthread_mutex_lock(&w->m);
    }
    pthread_mutex_unlock(&w->m);
    return 0;
}

static int load(int fd, off_t limit, int pages, int n) {
    Worker* ws = calloc(n ? n : 1, sizeof(Worker));
    for (int i = 0; i < n; i++) {
        pthread_mutex_init(&ws[i].m, 0);
        pthread_cond_init(&ws[i].c, 0);
        pthread_create(&ws[i].t, 0, work, &ws[i]);
    }
    usleep(200000);
    struct timespec c0, c1;
    off_t o = 0;
    clock_gettime(CLOCK_THREAD_CPUTIME_ID, &c0);
    double t0 = now();
    for (int i = 0; i < pages; i++) {
        if (n == 0) {
            if (pread(fd, sink + (i % 64) * 4096, 2048, o) < 0) return 1;
        } else {
            char* buf = malloc(2048);
            if (pread(fd, buf, 2048, o) < 0) return 1;
            Worker* w = &ws[i % n];
            pthread_mutex_lock(&w->m);
            while ((w->tail + 1) % QUEUE == w->head) {
                pthread_mutex_unlock(&w->m);
                sched_yield();
                pthread_mutex_lock(&w->m);
            }
            w->items[w->tail] = buf;
            w->tail = (w->tail + 1) % QUEUE;
            pthread_cond_signal(&w->c);
            pthread_mutex_unlock(&w->m);
        }
        o += 2048;
        if (o + 2048 > limit) o = 0;
    }
    double handed = now() - t0;
    clock_gettime(CLOCK_THREAD_CPUTIME_ID, &c1);
    for (int i = 0; i < n; i++) {
        pthread_mutex_lock(&ws[i].m);
        ws[i].stop = 1;
        pthread_cond_signal(&ws[i].c);
        pthread_mutex_unlock(&ws[i].m);
        pthread_join(ws[i].t, 0);
    }
    printf("%7d pages, %2d workers: %6.2f s, %5.1f us a page, the reading thread's processor time %.2f s\n",
           pages, n, now() - t0, handed / pages * 1e6,
           (c1.tv_sec - c0.tv_sec) + (c1.tv_nsec - c0.tv_nsec) / 1e9);
    return 0;
}

static pthread_mutex_t m = PTHREAD_MUTEX_INITIALIZER;
static pthread_cond_t there = PTHREAD_COND_INITIALIZER, back = PTHREAD_COND_INITIALIZER;
static long sent, taken;
static int stop;

static void* partner(void* arg) {
    pin(*(int*)arg);
    pthread_mutex_lock(&m);
    for (;;) {
        while (sent == taken && !stop) pthread_cond_wait(&there, &m);
        if (stop) break;
        taken = sent;
        pthread_cond_signal(&back);
    }
    pthread_mutex_unlock(&m);
    return 0;
}

static void pingpong(const char* what, int mine, int theirs, int n) {
    pthread_t t;
    stop = 0;
    sent = taken = 0;
    pin(mine);
    pthread_create(&t, 0, partner, &theirs);
    usleep(100000);
    double t0 = now();
    pthread_mutex_lock(&m);
    for (int i = 0; i < n; i++) {
        sent++;
        pthread_cond_signal(&there);
        while (taken != sent) pthread_cond_wait(&back, &m);
    }
    pthread_mutex_unlock(&m);
    printf("%-58s %7.2f us\n", what, (now() - t0) / n * 1e6);
    pthread_mutex_lock(&m);
    stop = 1;
    pthread_cond_signal(&there);
    pthread_mutex_unlock(&m);
    pthread_join(t, 0);
}

int main(int argc, char** argv) {
    if (argc < 3) return 2;
    int fd = open(argv[1], O_RDONLY);
    if (fd < 0) { perror(argv[1]); return 1; }
    off_t size = lseek(fd, 0, SEEK_END), limit = size < (256 << 20) ? size : (256 << 20);
    char buf[4096];
    for (off_t p = 0; p + 4096 <= limit; p += 4096) if (pread(fd, buf, 4096, p) < 0) return 1;
    if (strcmp(argv[2], "pingpong")) return load(fd, limit, atoi(argv[2]), argc > 3 ? atoi(argv[3]) : 0);
    int n = 200000;
    off_t o = 0;
    double t0 = now();
    for (int i = 0; i < n; i++) {
        if (pread(fd, buf, 2048, o) < 0) return 1;
        o += 2048;
        if (o + 2048 > limit) o = 0;
    }
    printf("%-58s %7.2f us\n", "a pread of 2 KB from the page cache", (now() - t0) / n * 1e6);
    t0 = now();
    for (int i = 0; i < n; i++) getppid();
    printf("%-58s %7.2f us\n", "a system call that does nothing (getppid)", (now() - t0) / n * 1e6);
    pingpong("wake a sleeping thread and sleep until woken back, one processor", 2, 2, 20000);
    pingpong("the same, the two threads on two processors", 2, 5, 20000);
    return 0;
}
