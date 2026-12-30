set -eu
x86_64-w64-mingw32-gcc -std=c11 -O2 -Wall -Wextra -Werror -municode -mwindows -static -s -Wl,--nxcompat,--dynamicbase,--high-entropy-va,--no-insert-timestamp check.c puff.c -o RafiCheck-v2.exe -lshell32 -lcomdlg32 -ladvapi32
