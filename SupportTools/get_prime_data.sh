#!/usr/bin/env bash

prime_base_url="https://prime-hunt-tools.web.app"

js_file="$(curl -s "$prime_base_url" | grep -Eo '"[^"]+\.js"' | grep -Eo '[^"]+')"
js_url="$prime_base_url/$js_file"

nb='[^{}]*' # non-braces
pattern="\\{ $nb expansion:[[:digit:]]+ ( $nb \\{ $nb ( $nb \\{ $nb \\} )* \\} )* $nb \\}"
pattern="$(echo "$pattern" | sed 's/ //g')"

# echo "######### pattern // $pattern"
# echo

echo "["

curl -Ls "$js_url" \
  | grep -Eo "$pattern" \
  | sed 's/!//g' \
  | sed -E 's/([[:alnum:]]+):/"\1":/g' \
  | jq -c '. | { map:.name, points: [ .points.[] | {id,x,y} ] }' \
  | tr '[A-Z]' '[a-z]' \
  | sed 's/$/,/g'

echo "]"

# echo
# echo "######### pattern // $pattern"
