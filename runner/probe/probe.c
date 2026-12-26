/*
 * The first program in every sandbox. It starts the program of the candidate, waits for it, and
 * then writes one line about time and memory to the error output. The runner cuts that line off.
 *
 * Only something inside the sandbox can measure this: Docker forgets a container the moment it
 * ends, and most programs end within milliseconds.
 *
 * Why a program cannot lie about itself:
 * - This is process 1 of its container. The kernel protects that one from every signal of the others.
 * - Its memory and its open files are closed to them, although they run as the same user.
 * - Before it writes, nothing else is left that could write after it. The last line is always this one.
 *
 * It is written in C and linked statically, so it runs in every image and needs almost no memory.
 */
#define _GNU_SOURCE
#include <errno.h>
#include <fcntl.h>
#include <poll.h>
#include <signal.h>
#include <stdio.h>
#include <string.h>
#include <sys/prctl.h>
#include <sys/resource.h>
#include <sys/wait.h>
#include <time.h>
#include <unistd.h>

/* Microseconds of a clock that nobody can set. */
static long long now_us(void) {
    struct timespec now;
    clock_gettime(CLOCK_MONOTONIC, &now);
    return now.tv_sec * 1000000LL + now.tv_nsec / 1000;
}

/* How often the kernel stopped a process of this sandbox at the memory limit. */
static long memory_kills(void) {
    /* The first path belongs to cgroup v2, the second one to the older v1. */
    const char *paths[] = {"/sys/fs/cgroup/memory.events", "/sys/fs/cgroup/memory/memory.oom_control"};
    for (int index = 0; index < 2; index++) {
        FILE *file = fopen(paths[index], "r");
        if (file == NULL) {
            continue;
        }
        char name[64];
        long value, kills = 0;
        while (fscanf(file, "%63s %ld", name, &value) == 2) {
            if (strcmp(name, "oom_kill") == 0) {
                kills = value;
            }
        }
        fclose(file);
        return kills;
    }
    return 0;
}

/* Writes everything, also when the program switched the shared pipe to "never wait". */
static void write_all(const char *text, size_t length) {
    while (length > 0) {
        ssize_t written = write(STDERR_FILENO, text, length);
        if (written > 0) {
            text += written;
            length -= (size_t)written;
        } else if (written < 0 && errno == EAGAIN) {
            struct pollfd pipe = {.fd = STDERR_FILENO, .events = POLLOUT};
            poll(&pipe, 1, 1000);
        } else if (written == 0 || errno != EINTR) {
            return;
        }
    }
}

int main(int argc, char **argv) {
    /* It ends every process that it can reach, so outside a container it must do nothing at all. */
    if (argc < 2 || getpid() != 1) {
        fputs("probe: only for process 1 of a sandbox\n", stderr);
        return 64;
    }
    /* Closes /proc/1 to everybody else. The program gets its own settings back when it starts. */
    prctl(PR_SET_DUMPABLE, 0);

    /* The child tells through this pipe that it could not start. A successful start closes it. */
    int start[2];
    if (pipe2(start, O_CLOEXEC) != 0) {
        return 70;
    }
    long long begin = now_us();
    pid_t program = fork();
    if (program == 0) {
        execvp(argv[1], argv + 1);
        int reason = errno;
        (void)!write(start[1], &reason, sizeof reason);
        _exit(127);
    }
    int start_error = program < 0 ? errno : 0;
    close(start[1]);
    /* Only the program reads the input and writes the output. */
    close(STDIN_FILENO);
    close(STDOUT_FILENO);

    /* Process 1 also inherits every process that lost its parent. */
    int status = 0;
    if (program > 0) {
        int ended = 0;
        pid_t who;
        do {
            who = waitpid(-1, &ended, 0);
        } while (who > 0 ? who != program : errno == EINTR);
        status = ended;
        (void)!read(start[0], &start_error, sizeof start_error);
    }
    long long wall_us = now_us() - begin;

    /* Whatever the program left behind ends here, and is counted as well. */
    do {
        kill(-1, SIGKILL);
    } while (waitpid(-1, NULL, 0) > 0 || errno == EINTR);

    struct rusage used;
    getrusage(RUSAGE_CHILDREN, &used);
    long long cpu_us = (used.ru_utime.tv_sec + used.ru_stime.tv_sec) * 1000000LL
        + used.ru_utime.tv_usec + used.ru_stime.tv_usec;

    /* The control character marks the line. The runner looks for the last one. */
    char line[160];
    int length = snprintf(line, sizeof line, "\x1e%d %lld %lld %ld %ld\n",
        start_error, wall_us, cpu_us, used.ru_maxrss, memory_kills());
    write_all(line, (size_t)length);

    /* The same codes that Docker uses for a program that runs alone. */
    return WIFSIGNALED(status) ? 128 + WTERMSIG(status) : WEXITSTATUS(status);
}
